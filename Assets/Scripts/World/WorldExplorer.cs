using System;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // Owns the campaign lobby. Only solo reuses the editor rig.
    [DefaultExecutionOrder(-500), DisallowMultipleComponent, RequireComponent(typeof(WorldGrid))]
    public sealed class WorldExplorer : MonoBehaviour
    {
        public PlayerController player;
        public Material sleeve, leather, trim;
        public MeshRenderer glove;
        public WorldGrid Grid => GetComponent<WorldGrid>();
        public CampaignState State { get; internal set; }
        public string Digest { get; private set; }
        public string SavePath => System.IO.Path.Combine(Application.persistentDataPath,"world-v2-"+seed+".json");
        string seed, address="127.0.0.1", port="7777", message="";
        bool busy, playing, leaving;
        WorldNetworkManager manager;

        void Awake()
        {
            player.gameObject.SetActive(false);
            seed=Grid.seed.ToString();
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            Application.runInBackground=true;
        }

        void OnGUI()
        {
            if(playing || leaving) return;
            GUILayout.BeginArea(new Rect(Screen.width/2-190,Screen.height/2-202,380,405),GUI.skin.box);
            GUILayout.Label("DEBT HUNT    /    Кампанія");
            if(!busy)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Seed");
                seed=GUILayout.TextField(seed,11,GUILayout.Width(170));
                if(GUILayout.Button("Випадковий")) seed=WorldRecipe.RandomSeed().ToString();
                GUILayout.EndHorizontal();
                bool valid=int.TryParse(seed,out int value);
                if(valid) seed=value.ToString();
                bool saved=valid && System.IO.File.Exists(SavePath);
                GUILayout.Label(saved ? "Збережена кампанія. Для нової введи інший seed." : "Нова кампанія");
                GUILayout.Label("IP хоста / порт UDP");
                GUILayout.BeginHorizontal();
                address=GUILayout.TextField(address,96,GUILayout.Width(238));
                port=GUILayout.TextField(port,5);
                GUILayout.EndHorizontal();
                bool ok=ushort.TryParse(port,out ushort udp) && udp>0;
                GUI.enabled=valid;
                if(GUILayout.Button(saved?"Продовжити соло":"Соло",GUILayout.Height(37))) Launch("solo",value,address,udp);
                GUI.enabled=ok && valid;
                if(GUILayout.Button(saved?"Продовжити як хост":"Створити сервер",GUILayout.Height(37))) Launch("host",value,address,udp);
                GUI.enabled=ok && address.Length>0;
                if(GUILayout.Button("Приєднатися",GUILayout.Height(37))) Launch("join",value,address,udp);
                GUI.enabled=true;
            }
            GUILayout.Label(message);
            GUILayout.EndArea();
        }

        public void Launch(string mode,int worldSeed,string ip,ushort udp)
        {
            if(busy) return;
            seed=worldSeed.ToString();
            busy=true;
            message="Підготовка світу…";
            StartCoroutine(Begin(mode,ip,udp));
        }

        System.Collections.IEnumerator Begin(string mode,string ip,ushort udp)
        {
            if(mode!="solo") Destroy(player.gameObject);
            yield return null;
            if(mode!="join")
            {
                WorldCampaign campaign;
                try
                {
                    campaign=System.IO.File.Exists(SavePath) ?
                        WorldCampaign.Load(System.IO.File.ReadAllText(SavePath)) :
                        WorldCampaign.Create(Grid.recipe,int.Parse(seed));
                    if(campaign.recipe.seed!=int.Parse(seed)) throw new InvalidOperationException("Seed mismatch in save");
                }
                catch(Exception e) { Fail(e.Message); Debug.LogException(e); yield break; }
                yield return Generate(campaign);
                if(leaving || Digest==null) yield break;
            }
            try
            {
                if(mode=="solo")
                {
                    var pose=Spawn();
                    player.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    player.gameObject.SetActive(true);
                    player.GetComponent<CharacterController>().Move(Vector3.down*.2f);
                    CreateState();
                    State.Initialize();
                    State.Enter("owner",player);
                    Play(player);
                    yield break;
                }
                var go=new GameObject("Campaign KCP");
                go.SetActive(false);
                var kcp=go.AddComponent<kcp2k.KcpTransport>();
                kcp.port=udp;
                kcp.Timeout=120000;
                manager=go.AddComponent<WorldNetworkManager>();
                manager.transport=kcp;
                manager.Configure(this);
                manager.networkAddress=ip;
                go.SetActive(true);
                message="Підключення…  F10 — меню";
                if(mode=="host") manager.StartHost();
                else manager.StartClient();
            }
            catch(Exception e) { Fail(e.Message); Debug.LogException(e); }
        }

        internal System.Collections.IEnumerator Generate(WorldCampaign campaign)
        {
            var sw=System.Diagnostics.Stopwatch.StartNew();
            using var steps=Grid.Generate(campaign).GetEnumerator();
            while(!leaving)
            {
                long start=sw.ElapsedMilliseconds;
                try
                {
                    do
                    {
                        if(!steps.MoveNext())
                        {
                            Digest=WorldNetworkManager.Fingerprint(Grid);
                            Debug.Log($"World seed {Grid.seed} ready in {sw.ElapsedMilliseconds} ms, digest {Digest}");
                            message="Синхронізація…";
                            yield break;
                        }
                        message=steps.Current;
                    } while(sw.ElapsedMilliseconds-start<14);
                }
                catch(Exception e) { Fail(e.Message); Debug.LogException(e); yield break; }
                yield return null;
            }
        }

        public GameObject CreateState()
        {
            var go=new GameObject("Campaign");
            go.SetActive(false);
            go.AddComponent<NetworkIdentity>();
            go.AddComponent<DayNightCycle>().CaptureSceneDay(RenderSettings.sun);
            go.AddComponent<GameManager>();
            State=go.AddComponent<CampaignState>();
            State.session=this;
            go.SetActive(true);
            return go;
        }

        void Play(PlayerController local)
        {
            playing=true;
            player=local;
            var view=player.GetComponentInChildren<Camera>();
            view.nearClipPlane=.03f;
            view.farClipPlane=Mathf.Max(500,Grid.recipe.streaming+100);
            view.fieldOfView=72;
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            view.gameObject.AddComponent<PrototypeHands>().Setup(player,sleeve,leather,trim,glove);
            PrototypeExpedition.BuildHud(transform,player,GameManager.Instance);
            player.SetCursorLocked(true);
            Debug.Log($"Campaign playable {Grid.seed}");
        }

        internal void Fail(string reason) => message=reason+"   F10 — меню";

        void Update()
        {
            if(!busy || leaving) return;
            if(!playing && manager && NetworkClient.localPlayer && State)
                Play(NetworkClient.localPlayer.GetComponent<PlayerController>());
            if(playing && Cursor.lockState!=CursorLockMode.Locked && Input.GetMouseButtonDown(0)) player.SetCursorLocked(true);
            if(Input.GetKeyDown(KeyCode.F10) || (manager && manager.disconnected && playing))
                StartCoroutine(Leave());
        }

        System.Collections.IEnumerator Leave()
        {
            leaving=true;
            if(State) State.SaveNow();
            if(manager && NetworkServer.active) manager.StopHost();
            else if(manager && NetworkClient.active) manager.StopClient();
            yield return null;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
#endif
        }

        public Pose Spawn(int slot=0)
        {
            Physics.SyncTransforms();
            var grid=Grid;
            var home=grid.locations[(int)WorldGrid.Site.Base];
            var entry=home.transform.TransformPoint(home.entrances[0]);
            var road=home.roadLinks.Length>0 ? home.transform.TransformPoint(home.roadLinks[0]) :
                entry-home.transform.forward*12;
            var controller=(player ? player.gameObject : CoopCatalogue.Load().playerPrefab).GetComponent<CharacterController>();
            float radius=controller.radius+.12f;
            var rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.SoloSpawn,slot));
            var axis=Vector3.ProjectOnPlane(road-entry,Vector3.up).normalized;
            for(int i=0;i<64;i++)
            {
                var p=entry+axis*(4.5f+(float)rng.NextDouble()*5)+home.transform.right*((float)rng.NextDouble()-.5f)*Mathf.Min(i,32)*.32f;
                var tile=grid.At(p);
                if(!tile) continue;
                var ground=tile.GetComponent<TerrainCollider>();
                if(!ground.Raycast(new Ray(p+Vector3.up*4,Vector3.down),out var hit,8) ||
                    Vector3.Angle(hit.normal,Vector3.up)>Mathf.Min(18,controller.slopeLimit)) continue;
                var foot=hit.point+Vector3.up*.08f;
                // Remote controllers are disabled on the host, so physics alone misses teammates.
                if(Application.isPlaying && PlayerHealth.AllPlayers.Exists(other=>other && !other.IsDead &&
                    (other.transform.position-foot).sqrMagnitude<2.25f)) continue;
                var lower=foot+Vector3.up*radius;
                var upper=foot+Vector3.up*(controller.height-radius+.25f);
                bool Blocked(Vector3 target)
                {
                    var delta=Vector3.ProjectOnPlane(target-foot,Vector3.up);
                    foreach(var obstacle in Physics.CapsuleCastAll(lower,upper,radius,delta.normalized,delta.magnitude,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        if(!obstacle.collider.GetComponentInParent<PlayerController>() &&
                            !obstacle.collider.GetComponentInParent<LootItem>()) return true;
                    return false;
                }
                if(Physics.CheckCapsule(lower,upper,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    || Blocked(entry) || Blocked(road)) continue;
                var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(entry-foot,Vector3.up));
                return new Pose(foot+Vector3.up*(controller.height*.5f-controller.center.y),facing);
            }
            throw new InvalidOperationException("No safe walking route between the cabin entrance and road.");
        }
    }
}
