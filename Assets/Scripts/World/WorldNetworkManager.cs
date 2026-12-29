using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed class WorldNetworkManager : PrototypeNetworkManager
    {
        // Independent of the terrain and save versions. Advance for incompatible session rules.
        public const int Protocol=10;
        [Serializable]
        sealed class Offer
        {
            public int version=-1; // Older clients deserialize this envelope as a raw WorldRecipe.
            public int protocol;
            public WorldRecipe world;
            public string content;
        }
        string offer,content;
        public struct Layout : NetworkMessage { public string recipe; }
        public struct Proof : NetworkMessage { public string digest, token, name; public byte perk; public ushort invite; }
        public struct Admission : NetworkMessage { public bool accepted, stranger; }
        readonly Dictionary<int,string> admitted=new();
        readonly Dictionary<int,(string name,Perk perk)> guests=new();
        readonly HashSet<int> asked=new();
        WorldExplorer session;
        GameObject wolf;
        protected override GameObject Predator => wolf;
        protected override GameObject CreateSharedWorld() => session.CreateState();

        public void Configure(WorldExplorer explorer)
        {
            session=explorer;
            var assets=CoopCatalogue.Load();
            wolf=assets.identities.First(e=>e.prefab.GetComponent<WerewolfAI>()).prefab;
            playerPrefab=assets.playerPrefab;
            maxConnections=4;
            // A friend whose game crashed says no goodbye. He would stand in the forest and keep his place for two minutes.
            disconnectInactiveConnections=true;
            disconnectInactiveTimeout=45;
            autoStartServerBuild=false;
            autoCreatePlayer=false;
            dontDestroyOnLoad=false;
            runInBackground=true;
            // One mistake in a message must cost a line in the log, not the whole evening. The host registers the
            // messages of his own player before Mirror copies this setting, so it is set there, too.
            exceptionsDisconnect=NetworkClient.exceptionsDisconnect=false;
            spawnPrefabs.Clear();
            foreach(var entry in assets.identities) Register(entry);
            content=ContentId(explorer.Grid,assets);
            offer=JsonUtility.ToJson(new Offer {protocol=Protocol,world=explorer.Grid.recipe,content=content});
        }

        // Check the whole authored library before allocating terrain. Exclude renderer-only changes.
        static string ContentId(WorldGrid grid,CoopCatalogue assets)
        {
            using var bytes=new MemoryStream();
            using var writer=new BinaryWriter(bytes);
            void Vector(Vector3 p)
            {
                writer.Write(Mathf.RoundToInt(p.x*1000));
                writer.Write(Mathf.RoundToInt(p.y*1000));
                writer.Write(Mathf.RoundToInt(p.z*1000));
            }
            foreach(var entry in assets.identities.OrderBy(e=>e.guid,StringComparer.Ordinal))
            {
                writer.Write(entry.guid);
                writer.Write(entry.prefab.name);
            }
            foreach(var poi in grid.library)
            {
                writer.Write(poi.name);
                foreach(var points in new[]{poi.entrances,poi.loot,poi.interactions,poi.patrol})
                {
                    writer.Write(points.Length);
                    foreach(var p in points) Vector(p);
                }
                var shapes=poi.GetComponentsInChildren<Collider>(true);
                writer.Write(shapes.Length);
                foreach(var c in shapes)
                {
                    writer.Write(c.name);
                    writer.Write(c.GetType().Name);
                    writer.Write(c.isTrigger);
                    Vector(c.transform.position);
                    Vector(c.transform.forward);
                    Vector(c.transform.up);
                    Vector(c.transform.lossyScale);
                    if(c is BoxCollider box) { Vector(box.center); Vector(box.size); }
                    if(c is CapsuleCollider cap) { Vector(cap.center); writer.Write(cap.radius); writer.Write(cap.height); writer.Write(cap.direction); }
                    if(c is SphereCollider ball) { Vector(ball.center); writer.Write(ball.radius); }
                    if(c is MeshCollider mesh && mesh.sharedMesh)
                    {
                        writer.Write(mesh.sharedMesh.name);
                        writer.Write(mesh.sharedMesh.vertexCount);
                        Vector(mesh.sharedMesh.bounds.center);
                        Vector(mesh.sharedMesh.bounds.size);
                    }
                }
            }
            using var sha=SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(bytes.GetBuffer(),0,(int)bytes.Length));
        }

        // Hash generated content, including order-independent tile payloads, not Unity instance IDs.
        public static string Fingerprint(WorldGrid grid)
        {
            string digest=null;
            foreach(var _ in Fingerprint(grid,made=>digest=made)) { }
            return digest;
        }

        // Tile by tile, the screen is alive meanwhile.
        internal static IEnumerable<string> Fingerprint(WorldGrid grid,Action<string> done)
        {
            using var buffer=new MemoryStream();
            using var w=new BinaryWriter(buffer);
            void Point(Vector3 p)
            {
                w.Write(Mathf.RoundToInt(p.x*100));
                w.Write(Mathf.RoundToInt(p.y*100));
                w.Write(Mathf.RoundToInt(p.z*100));
            }
            w.Write(JsonUtility.ToJson(grid.recipe));
            foreach(var route in grid.routes)
            {
                w.Write((int)route.from); w.Write((int)route.to); w.Write(route.width);
                foreach(var p in route.points) Point(p);
            }
            foreach(var site in grid.locations)
            {
                w.Write(site.Id); w.Write(site.variant);
                Point(site.transform.position); Point(site.transform.forward);
                foreach(var p in site.loot) Point(p);
                foreach(var p in site.entrances) Point(p);
            }
            foreach(var tile in grid.chunks.OrderBy(c=>c.Id,StringComparer.Ordinal))
            {
                w.Write(tile.Id);
                w.Write(tile.generated??tile.forest.bytes);
                int n=grid.resolution;
                foreach(float h in tile.surface.terrainData.GetHeights(0,0,n,n))
                    w.Write((ushort)Mathf.RoundToInt(h*32767));
                yield return "Fingerprint";
            }
            using var hash=SHA256.Create();
            done(Convert.ToBase64String(hash.ComputeHash(buffer.GetBuffer(),0,(int)buffer.Length)));
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            CampaignVoice.Serve();
            NetworkServer.RegisterHandler<Proof>(Check);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            CampaignVoice.Listen();
            NetworkClient.RegisterHandler<Layout>(Generate);
            NetworkClient.RegisterHandler<Admission>(message=>
            {
                if(!message.accepted)
                {
                    session.Fail(message.stranger ? "From the internet, the host only lets people in with a code. Ask for a new one." :
                        "The two worlds don't match, or this player is already in the game.");
                    StopClient();
                    return;
                }
                NetworkClient.Ready();
                NetworkClient.AddPlayer();
            });
        }

        public override void OnServerConnect(NetworkConnectionToClient conn) =>
            conn.Send(new Layout { recipe=offer });

        // NetworkManager normally marks the connection ready immediately.
        public override void OnClientConnect() { }

        bool loading;

        void Generate(Layout message)
        {
            if(session.Leaving) return; // He has just turned back.
            if(loading || NetworkClient.ready) { StopClient(); return; }
            loading=true;
            StartCoroutine(PrepareClient(message));
        }

        System.Collections.IEnumerator PrepareClient(Layout message)
        {
            if(!NetworkServer.active)
            {
                WorldCampaign campaign;
                try
                {
                    var info=JsonUtility.FromJson<Offer>(message.recipe);
                    if(info==null || info.protocol!=Protocol || info.world==null)
                        throw new InvalidDataException("The host runs a different version of the game. Both sides need the same one.");
                    if(info.content!=content)
                        throw new InvalidDataException("The host runs a different build of the game. Both sides need the same one.");
                    var recipe=info.world;
                    if(recipe.Problem(session.Grid) is string error) throw new InvalidDataException(error);
                    campaign=WorldCampaign.Create(recipe,recipe.seed);
                }
                catch(Exception e) { session.Fail(e.Message); StopClient(); yield break; }
                yield return session.Generate(campaign);
                if(!NetworkClient.isConnected) yield break;
                if(session.Digest==null) { StopClient(); yield break; }
                yield return session.Prepare(false);
                if(!NetworkClient.isConnected) yield break;
                if(session.Failed) { StopClient(); yield break; }
            }
            try
            {
                const string key="DebtHunt.WorldProfile";
                string token=PlayerPrefs.GetString(key);
                if(string.IsNullOrEmpty(token))
                {
                    token=Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString(key,token);
                    PlayerPrefs.Save();
                }
                NetworkClient.Send(new Proof {digest=SessionProof,token=token,name=CampaignProfile.Name,perk=(byte)CampaignProfile.Chosen,
                    invite=Invite});
            }
            catch(Exception e) { session.Fail(e.Message); Debug.LogException(e); StopClient(); }
        }

        string SessionProof => $"{Protocol}.{content}.{session.Digest}";
        internal ushort Invite; // Read from the friend's code.

        void Check(NetworkConnectionToClient conn,Proof proof)
        {
            // One answer for one connection, or somebody could try every invitation until one fits.
            if(!asked.Add(conn.connectionId)) { conn.Disconnect(); return; }
            bool here=conn==NetworkServer.localConnection;
            string key=here ? "owner" : proof.token;
            bool stranger=!here && !CampaignOnline.Admits(conn.address,proof.invite);
            // Whoever comes back after a crash finds his dead connection still in the list. A silent one makes room.
            if(!here && !stranger && key!="owner" && admitted.ContainsValue(key))
            {
                int old=admitted.First(a=>a.Value==key).Key;
                if(NetworkServer.connections.TryGetValue(old,out var ghost) && Time.time-ghost.lastMessageTime>3) ghost.Disconnect();
            }
            bool ok=!stranger && proof.digest==SessionProof && (here || Guid.TryParseExact(key,"N",out _)) && !admitted.ContainsValue(key);
            if(ok)
            {
                admitted.Add(conn.connectionId,key);
                guests[conn.connectionId]=(proof.name,Enum.IsDefined(typeof(Perk),(int)proof.perk) ? (Perk)proof.perk : Perk.None);
            }
            conn.Send(new Admission {accepted=ok,stranger=stranger});
        }

        public override void OnServerReady(NetworkConnectionToClient conn)
        {
            if(!admitted.ContainsKey(conn.connectionId)) { conn.Disconnect(); return; }
            base.OnServerReady(conn);
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
            if(!conn.isReady || !admitted.TryGetValue(conn.connectionId,out var key)) { conn.Disconnect(); return; }
            if(!session.State.WhereHeStood(key,out var pose)) pose=session.Spawn(numPlayers);
            var avatar=Instantiate(playerPrefab,pose.position,pose.rotation);
            NetworkServer.AddPlayerForConnection(conn,avatar);
            guests.TryGetValue(conn.connectionId,out var guest);
            session.State.Enter(key,avatar.GetComponent<PlayerController>(),guest.perk,guest.name);
            session.State.Crew(numPlayers);
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            guests.Remove(conn.connectionId);
            asked.Remove(conn.connectionId);
            if(admitted.Remove(conn.connectionId,out var key) && session && session.State)
                try { session.State.Depart(key); }
                catch(Exception e) { Debug.LogException(e); } // His body has to go in any case.
            base.OnServerDisconnect(conn);
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            if(session && session.Playing) session.Fail("The host is gone, or the line is. The campaign is saved in the host's game.");
            else if(session) session.Fail("The connection was closed. The game may be full. Otherwise check the code or the address, and that both sides run the same version.");
        }

        public override void OnApplicationQuit()
        {
            if(session && session.State) session.State.Close();
            base.OnApplicationQuit();
        }
    }
}
