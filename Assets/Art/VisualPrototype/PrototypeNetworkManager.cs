using Mirror;
using UnityEngine;

namespace DebtHunt.Art
{
    public class PrototypeNetworkManager : DebtHuntNetworkManager
    {
        const uint WorldId = 0xD3070008;
        PrototypeLocalSession session;
        Transform[] starts;
        public bool disconnected;

        public void Configure(PrototypeLocalSession scene, Vector3 origin, Quaternion facing)
        {
            session = scene;
            var assets = CoopCatalogue.Load();
            playerPrefab = assets.playerPrefab;
            maxConnections = 4;
            autoCreatePlayer = true;
            runInBackground = true;
            dontDestroyOnLoad = false;
            spawnPrefabs.Clear();
            foreach (var entry in assets.identities) Register(entry);
            starts = new Transform[4];
            for (int i=0; i<4; i++)
            {
                var p = origin + facing * new Vector3((i%2-.5f)*1.25f,0,-(i/2)*1.25f);
                p.y = scene.terrain.SampleHeight(p) + scene.terrain.transform.position.y;
                var mark = new GameObject("Road spawn " + i).transform;
                mark.SetParent(transform,false);
                mark.SetPositionAndRotation(p,facing);
                starts[i] = mark;
            }
            SetSpawnPoints(starts);
        }

        protected virtual GameObject Predator => session.predator.gameObject;
        protected virtual GameObject CreateSharedWorld() => PrototypeExpedition.CreateWorld(session,true);

        protected void Register(CoopCatalogue.Entry entry)
        {
            var prefab = entry.prefab;
            if (spawnPrefabs.Contains(prefab)) return;
            // Legacy prefabs can serialize a zero asset ID in a standalone build.
            if (prefab.GetComponent<NetworkIdentity>().assetId == 0)
            {
                NetworkClient.RegisterPrefab(prefab,NetworkIdentity.AssetGuidToUint(new System.Guid(entry.guid)));
                NetworkClient.UnregisterPrefab(prefab);
            }
            if (prefab != playerPrefab && prefab != Predator) spawnPrefabs.Add(prefab);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            var world = CreateSharedWorld();
            NetworkServer.Spawn(world,WorldId);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.RegisterSpawnHandler(WorldId,
                (SpawnMessage _) => CreateSharedWorld(), obj => Destroy(obj));
            if (!NetworkServer.active)
            {
                var prefab = Predator;
                NetworkClient.RegisterSpawnHandler(prefab.GetComponent<NetworkIdentity>().assetId,
                    (SpawnMessage msg) =>
                    {
                        // Remote wolves are driven by NetworkTransform. Never start an agent without a bake.
                        var staging = new GameObject("Wolf staging");
                        staging.SetActive(false);
                        var remote = Instantiate(prefab,msg.position,msg.rotation,staging.transform);
                        remote.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
                        remote.transform.SetParent(null,true);
                        Destroy(staging);
                        return remote;
                    }, obj => Destroy(obj));
            }
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            if (session && conn.identity && conn.identity.TryGetComponent<PlayerInventory>(out var inventory))
            {
                var origin = inventory.transform.position;
                int i = 0;
                foreach (var item in inventory.ExtractAllItems())
                {
                    var p = origin + Quaternion.Euler(0,90*i++,0)*Vector3.forward*.55f;
                    p.y = session.terrain.SampleHeight(p) + session.terrain.transform.position.y + .22f;
                    item.DropToWorldAuthoritative(p,Quaternion.identity);
                }
            }
            base.OnServerDisconnect(conn);
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            disconnected = true;
        }
    }
}
