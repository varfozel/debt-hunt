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
        public struct Layout : NetworkMessage { public string recipe; }
        public struct Proof : NetworkMessage { public string digest, token; }
        public struct Admission : NetworkMessage { public bool accepted; }
        readonly Dictionary<int,string> admitted=new();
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
            autoStartServerBuild=false;
            autoCreatePlayer=false;
            dontDestroyOnLoad=false;
            runInBackground=true;
            spawnPrefabs.Clear();
            foreach(var entry in assets.identities) Register(entry);
        }

        // Hash generated content, including order-independent tile payloads, not Unity instance IDs.
        public static string Fingerprint(WorldGrid grid)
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
            }
            using var hash=SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(buffer.GetBuffer(),0,(int)buffer.Length));
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            NetworkServer.RegisterHandler<Proof>(Check);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.RegisterHandler<Layout>(Generate);
            NetworkClient.RegisterHandler<Admission>(message=>
            {
                if(!message.accepted) { session.Fail("Світ не збігається або профіль уже в грі."); StopClient(); return; }
                NetworkClient.Ready();
                NetworkClient.AddPlayer();
            });
        }

        public override void OnServerConnect(NetworkConnectionToClient conn) =>
            conn.Send(new Layout { recipe=JsonUtility.ToJson(session.Grid.recipe) });

        // NetworkManager normally marks the connection ready immediately.
        public override void OnClientConnect() { }

        bool loading;

        void Generate(Layout message)
        {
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
                    var recipe=JsonUtility.FromJson<WorldRecipe>(message.recipe);
                    campaign=WorldCampaign.Create(recipe,recipe.seed);
                }
                catch(Exception e) { session.Fail(e.Message); StopClient(); yield break; }
                yield return session.Generate(campaign);
                if(!NetworkClient.isConnected) yield break;
                if(session.Digest==null) { StopClient(); yield break; }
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
                NetworkClient.Send(new Proof {digest=session.Digest,token=token});
            }
            catch(Exception e) { session.Fail(e.Message); Debug.LogException(e); StopClient(); }
        }

        void Check(NetworkConnectionToClient conn,Proof proof)
        {
            if(admitted.ContainsKey(conn.connectionId)) { conn.Disconnect(); return; }
            string key=conn==NetworkServer.localConnection ? "owner" : proof.token;
            bool ok=proof.digest==session.Digest && (conn==NetworkServer.localConnection ||
                Guid.TryParseExact(key,"N",out _)) && !admitted.ContainsValue(key);
            if(ok) admitted.Add(conn.connectionId,key);
            conn.Send(new Admission {accepted=ok});
        }

        public override void OnServerReady(NetworkConnectionToClient conn)
        {
            if(!admitted.ContainsKey(conn.connectionId)) { conn.Disconnect(); return; }
            base.OnServerReady(conn);
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
            if(!conn.isReady || !admitted.TryGetValue(conn.connectionId,out var key)) { conn.Disconnect(); return; }
            var pose=session.Spawn(numPlayers);
            var avatar=Instantiate(playerPrefab,pose.position,pose.rotation);
            NetworkServer.AddPlayerForConnection(conn,avatar);
            session.State.Enter(key,avatar.GetComponent<PlayerController>());
            GameManager.Instance.UpdateDebtForPlayerCount(numPlayers);
            if(WerewolfAI.ActiveInstance) WerewolfAI.ActiveInstance.UpdateHealthForPlayerCount(numPlayers);
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            if(admitted.Remove(conn.connectionId,out var key) && session && session.State)
                session.State.Depart(key);
            base.OnServerDisconnect(conn);
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            if(session) session.Fail("З’єднання закрито. Перевір IP, порт і версію світу.");
        }

        public override void OnApplicationQuit()
        {
            if(session && session.State) session.State.SaveNow();
            base.OnApplicationQuit();
        }
    }
}
