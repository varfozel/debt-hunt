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
        public string SavePath => WorldCampaign.PathFor(seed);
        int seed;
        string message="";
        bool busy, opening, playing, leaving, failed;
        ushort invite,open;
        CampaignOnline.Door told;
        int shown=-1;
        float waiting;
        CampaignLobby lobby;
        CampaignTraversal traversal;
        CampaignBounds bounds;
        WorldNetworkManager manager;

        void Awake()
        {
            player.gameObject.SetActive(false);
            seed=Grid.seed;
            lobby=new CampaignLobby(Grid);
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            Application.runInBackground=true;
            CampaignProfile.Apply();
            if(CampaignAutotest.Wanted) CampaignAutotest.Begin(this);
        }

        void OnGUI()
        {
            if(leaving) return;
            if(playing) traversal?.Draw();
            else lobby.Draw(this,busy,message,failed);
        }

        public void Launch(string mode,int worldSeed,string ip,ushort udp)
        {
            if(busy || leaving) return;
            seed=worldSeed;
            busy=true;
            way=mode;
            stood=blinked=0;
            loading.Restart();
            message="Preparing the world…";
            CampaignDrafts.Begin();
            CampaignKit.Ask();
            invite=0;
            CampaignOnline.StopSearch();
            if(mode=="join" && !CampaignOnline.Read(ip,udp,out ip,out udp,out invite))
            {
                Fail("That is neither a code nor an address. Ask your friend to send the code again.");
                return;
            }
            StartCoroutine(Begin(mode,ip,udp));
        }

        System.Collections.IEnumerator Begin(string mode,string ip,ushort udp)
        {
            // The baked solo rig must be gone before a network avatar can spawn.
            if(mode!="solo") Destroy(player.gameObject);
            yield return null;
            if(leaving) yield break;
            if(mode!="join")
            {
                WorldCampaign campaign;
                try
                {
                    campaign=!CampaignState.Sandbox && System.IO.File.Exists(SavePath) ?
                        WorldCampaign.ReadSlot(seed,Grid) :
                        WorldCampaign.Create(Grid.recipe,seed);
                }
                catch(Exception e) { Fail(e.Message); Debug.LogException(e); yield break; }
                yield return Generate(campaign);
                if(leaving || Digest==null) yield break;
                message="The wolf is learning every path. This takes a few seconds.";
                yield return null;
                if(leaving) yield break;
                if(mode=="solo")
                {
                    try { solo=Spawn(); }
                    catch(Exception e) { Fail(e.Message); Debug.LogException(e); yield break; }
                }
                yield return Prepare(true);
                if(leaving || failed) yield break;
                message="Synchronizing…";
                yield return null;
                if(leaving) yield break;
            }
            try
            {
                if(mode=="solo")
                {
                    player.transform.SetPositionAndRotation(solo.position,solo.rotation);
                    player.gameObject.SetActive(true);
                    player.GetComponent<CharacterController>().Move(Vector3.down*.2f);
                    CreateState();
                    State.Initialize();
                    bool back=State.WhereHeStood("owner",out var stood);
                    if(back) player.transform.SetPositionAndRotation(stood.position,stood.rotation);
                    StepOut(back);
                    if(CampaignState.Sandbox)
                    {
                        State.SandboxBegin();
                        player.transform.SetPositionAndRotation(State.SandboxFoot.position,State.SandboxFoot.rotation);
                        Physics.SyncTransforms();
                    }
                    State.Enter("owner",player,CampaignProfile.Chosen,CampaignProfile.Name);
                    StartCoroutine(Play(player));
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
                manager.Invite=invite;
                go.SetActive(true);
                message="Connecting…";
                if(mode=="host")
                {
                    manager.StartHost();
                    // Mirror only logs what goes wrong while the world is restored.
                    if(!State || !State.Owner)
                    {
                        Fail("The world did not start. The reason is in the game log.");
                        manager.StopHost();
                        yield break;
                    }
                    open=udp;
                    if(CampaignOnline.Welcome) CampaignOnline.Open(udp);
                }
                else
                {
                    waiting=Time.unscaledTime+15;
                    manager.StartClient();
                }
            }
            catch(Exception e)
            {
                Fail(e is System.Net.Sockets.SocketException ?
                    $"Port {udp} can't be opened. Another program may be using it. Close that program or choose another port." : e.Message);
                Debug.LogException(e);
                // Mirror remembers a server that never got its port, and the next one would let nobody in.
                if(mode!="solo") { NetworkServer.Shutdown(); NetworkClient.Shutdown(); }
            }
        }

        System.Collections.Generic.IEnumerable<string> Made(WorldCampaign campaign)
        {
            foreach(string stage in Grid.Generate(campaign)) yield return stage;
            foreach(string stage in WorldNetworkManager.Fingerprint(Grid,digest=>Digest=digest)) yield return stage;
        }

        internal System.Collections.IEnumerator Generate(WorldCampaign campaign)
        {
            var sw=System.Diagnostics.Stopwatch.StartNew();
            using var steps=Made(campaign).GetEnumerator();
            while(!leaving && !failed)
            {
                long start=sw.ElapsedMilliseconds;
                try
                {
                    do
                    {
                        if(!steps.MoveNext())
                        {
                            Debug.Log($"World seed {Grid.seed} ready in {sw.ElapsedMilliseconds} ms, digest {Digest}");
                            message="Synchronizing…";
                            yield break;
                        }
                        message=steps.Current;
                    } while(sw.ElapsedMilliseconds-start<14);
                }
                catch(Exception e) { Fail("This world could not be built. Try another code."); Debug.LogException(e); yield break; }
                yield return null;
            }
        }

        // Everything that is set up before the game begins: the fence, the things, the wolf's paths. Nothing of the game runs yet: no day,
        // no player, no save. So whoever turns back now leaves nothing behind.
        internal System.Collections.IEnumerator Prepare(bool owner)
        {
            while(!leaving && !(CampaignDrafts.Ready && CampaignKit.Ready)) yield return null;
            if(leaving) yield break;
            Learning=true;
            // Rays ask for what stands there while it is still being set up. A physics step between two slices would change what they hit, and
            // host and guest would lay out two different yards. So nothing moves on by itself: only the calls in the code count.
            Physics.simulationMode=SimulationMode.Script;
            yield return Sliced(Prepared(owner));
            Physics.simulationMode=SimulationMode.FixedUpdate;
            Learning=false;
        }
        System.Collections.Generic.IEnumerable<object> Prepared(bool owner)
        {
            foreach(var step in HudArt.Draw()) yield return step;
            _=CampaignFonts.Text;
            yield return null;
            _=CampaignFonts.Strong;
            yield return null;
            _=CampaignFonts.Stamp;
            yield return null;
            MakeState();
            yield return null;
            foreach(var step in State.Prepare(owner)) yield return step;
        }

        // Behind the loading screen twenty pictures a second are plenty: the bar has to move, nothing else.
        const long Slice=40;
        System.Collections.IEnumerator Sliced(System.Collections.Generic.IEnumerable<object> work)
        {
            using var steps=work.GetEnumerator();
            var watch=System.Diagnostics.Stopwatch.StartNew();
            while(!leaving && !failed)
            {
                watch.Restart();
                try
                {
                    do if(!steps.MoveNext()) yield break;
                    while(steps.Current!=CampaignState.Pause && watch.ElapsedMilliseconds<CampaignAutotest.Slices(Slice));
                }
                catch(Exception e)
                {
                    Fail("The world did not start. The reason is in the game log.");
                    Debug.LogException(e);
                    yield break;
                }
                yield return null;
            }
        }

        Pose solo;
        internal bool Learning { get; private set; }
        internal float Learned => State ? State.Prepared : 0;

        // Before the forest goes. The other threads still read it.
        void DropPaths() { if(State) State.Forget(); }

        void OnApplicationQuit() => DropPaths();

        // What Prepare has made. The clock and the bank wake up only now.
        public GameObject CreateState()
        {
            if(!State) MakeState();
            State.GetComponent<DayNightCycle>().enabled=State.GetComponent<GameManager>().enabled=true;
            return State.gameObject;
        }

        void MakeState()
        {
            var go=new GameObject("Campaign");
            go.SetActive(false);
            go.AddComponent<NetworkIdentity>();
            var clock=go.AddComponent<DayNightCycle>();
            clock.CaptureSceneDay(RenderSettings.sun);
            clock.enabled=go.AddComponent<GameManager>().enabled=false;
            State=go.AddComponent<CampaignState>();
            State.session=this;
            State.enabled=false;
            go.SetActive(true);
        }

        // The fence, the cart and all the other things came after the place was chosen. Nobody begins inside one of them:
        // the way out may lead through the ground.
        // Where he comes back to has been looked at already, and more kindly: a thing at his feet or a slope sends nobody home.
        void StepOut(bool back)
        {
            var body=player.GetComponent<CharacterController>();
            body.enabled=false;
            Physics.SyncTransforms();
            var foot=player.transform.position+Vector3.up*(body.center.y-body.height*.5f);
            float r=body.radius+.05f;
            if(!back && Physics.CheckCapsule(foot+Vector3.up*(r+.06f),foot+Vector3.up*(body.height-r),r,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var pose=Spawn();
                Debug.Log($"Something stands at {player.transform.position:0.0}, he begins at {pose.position:0.0}");
                player.transform.SetPositionAndRotation(pose.position,pose.rotation);
            }
            body.enabled=true;
        }

        System.Collections.IEnumerator Play(PlayerController local)
        {
            opening=true;
            traversal=new CampaignTraversal(Grid);
            bounds=new CampaignBounds(Grid);
            player=local;
            // Everybody's own machine counts his steps.
            player.NoiseScale=CampaignProfile.Chosen==Perk.QuietBoots ? .67f : 1;
            var view=player.GetComponentInChildren<Camera>();
            view.nearClipPlane=.03f;
            view.farClipPlane=Mathf.Max(500,Grid.recipe.streaming+100);
            view.fieldOfView=CampaignProfile.Fov;
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            view.gameObject.AddComponent<PrototypeHands>().Setup(player,sleeve,leather,trim,glove);
            // One that fails must not take the others with it: no menu, no cursor, no voice.
            void Dress(Action part)
            {
                try { part(); }
                catch(Exception e) { Debug.LogException(e); }
            }
            yield return null;
            foreach(var _ in CampaignHud.Build(transform,player,State))
            {
                yield return null;
                if(leaving || !player) yield break;
            }
            Dress(()=>CampaignMenu.Build(this,State,player));
            yield return null;
            if(leaving || !player) yield break;
            Dress(()=>CampaignBodies.Attach(State,player));
            Dress(()=>CampaignGhost.Attach(State,player));
            yield return null;
            if(leaving || !player) yield break;
            Dress(()=>CampaignVoice.Attach(State,player));
            Dress(()=>CampaignGuide.Attach(State));
            CampaignProfile.Changed+=Settings;
            Settings();
            player.SetCursorLocked(true);
            Debug.Log($"Campaign playable {Grid.seed}");
            StartCoroutine(Open(view));
        }

        // The loading screen stays until the card has seen everything that will turn up suddenly.
        System.Collections.IEnumerator Open(Camera view)
        {
            var warm=CampaignWarm.Up(view);
            for(;;)
            {
                bool more=false;
                try { more=!leaving && warm.MoveNext(); }
                catch(Exception e) { Debug.LogException(e); }
                if(!more) break;
                yield return null;
            }
            warm.Dispose();
            for(float end=Time.realtimeSinceStartup+15;!leaving && State.Scenery.Weather && !State.Scenery.Weather.Settled && Time.realtimeSinceStartup<end;) yield return null;
            // The ground is new, too. He starts when it bears him.
            for(float end=Time.realtimeSinceStartup+8;!leaving && player && Time.realtimeSinceStartup<end;)
            {
                if(!bounds.Hold(player) && bounds.Firm(player.transform.position)) break;
                yield return null;
            }
            if(leaving) yield break;
            // Somebody is waiting for him in the yard.
            if(State.Meeting)
            {
                var to=State.Scenery.MeetingStand-player.transform.position;
                to.y=0;
                if(to.sqrMagnitude>.2f) player.transform.rotation=Quaternion.LookRotation(to);
            }
            playing=true;
            Blink();
            loading.Stop();
            Debug.Log(FormattableString.Invariant($"Loading of {Grid.seed} ({way}): {blinked:0.0} s from the click to the first step, longest standstill {stood:0.00} s"));
            lobby=null;
            CampaignHud.Fade(1,.01f);
            yield return null;
            CampaignHud.Fade(0,1.1f);
        }

        void Settings()
        {
            CampaignProfile.Apply();
            if(player && player.GetComponentInChildren<PlayerCamera>(true) is PlayerCamera eyes)
            {
                eyes.EnableHeadBob=CampaignProfile.HeadBob;
                eyes.GetComponent<Camera>().fieldOfView=CampaignProfile.Fov;
            }
        }

        internal ushort Port => open; // Zero unless this machine is the host.
        internal bool Playing => playing;
        internal bool Failed => failed;
        internal bool Leaving => leaving;
        internal string Message => message;

        internal void Fail(string reason)
        {
            if(failed || leaving) return;
            failed=true;
            message=reason;
        }

        internal void ReturnToMenu()
        {
            if(busy && !leaving) StartCoroutine(Leave());
        }

        // A guest hears from the host many times a second. When the line is dead the forest stands still, and somebody has to tell him why.
        // The host lets a silent friend go after 45 seconds, and it is the same here.
        float nagged;
        void Listen()
        {
            float silent=Time.time-NetworkClient.connection.lastMessageTime;
            if(silent>45) { NetworkClient.Disconnect(); return; }
            if(silent<5 || Time.unscaledTime<nagged) return;
            nagged=Time.unscaledTime+4;
            CampaignHud.Say("No word from the host. Hold on.",4);
        }

        // The host's card for the others in the house, and what became of the door to the internet.
        void Door()
        {
            int now=manager.numPlayers*100+State.Clock.CurrentDay;
            if(shown!=now)
            {
                shown=now;
                CampaignOnline.Show(WorldNetworkManager.Protocol,CampaignProfile.Name,seed,open,manager.numPlayers,State.Clock.CurrentDay);
            }
            if(told==CampaignOnline.State) return;
            told=CampaignOnline.State;
            if(told==CampaignOnline.Door.Open) CampaignHud.Say($"Friends on the internet join with the code {CampaignOnline.Code}. You can find it in the pause menu.",16);
            else if(told==CampaignOnline.Door.Refused) CampaignHud.Say(CampaignOnline.Why,16);
        }

        void OnDestroy()
        {
            DropPaths();
            Physics.simulationMode=SimulationMode.FixedUpdate;     // whoever turns back while it is being set up
            Time.timeScale=1;
            CampaignProfile.Hurry=false;
            CampaignOnline.Leave();
            CampaignProfile.Changed-=Settings;
            traversal?.Dispose();
        }

        // From the click to the first step, and the longest picture on the way. One line in the log of every loading.
        readonly System.Diagnostics.Stopwatch loading=new();
        double blinked,stood;
        string way;
        void Blink()
        {
            double now=loading.Elapsed.TotalSeconds;
            stood=Math.Max(stood,now-blinked);
            blinked=now;
        }

        void Update()
        {
            if(loading.IsRunning) Blink();
            CampaignProfile.Hurry=busy && !playing && !failed && !leaving;
            if(!busy || leaving) return;
            if(!opening && !failed && manager && NetworkClient.localPlayer && State)
                StartCoroutine(Play(NetworkClient.localPlayer.GetComponent<PlayerController>()));
            if(playing && player && !CampaignMenu.Open && Cursor.lockState!=CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                player.SetCursorLocked(true);
            if(playing && player)
            {
                traversal.Update(player.transform.position);
                bounds.Update(player);
            }
            if(playing && open!=0 && State) Door();
            if(playing && !failed && !NetworkServer.active && NetworkClient.connection!=null) Listen();
            // KCP alone would knock on a wrong address for two minutes without a word.
            if(waiting>0 && Time.unscaledTime>waiting)
            {
                waiting=0;
                if(!playing && !failed && !NetworkClient.isConnected)
                    message="The host does not answer. Check the code or the address, and that the host is in the game.";
            }
            // A host that crashed says no goodbye either. Nobody should walk through a frozen forest for two minutes.
            if(playing && manager && !NetworkServer.active && NetworkClient.isConnected &&
                Time.time-NetworkClient.connection.lastMessageTime>20) manager.StopClient();
            if(Input.GetKeyDown(KeyCode.F10) || (manager && manager.disconnected && playing))
                ReturnToMenu();
        }

        System.Collections.IEnumerator Leave()
        {
            leaving=true;
            DropPaths();
            Time.timeScale=1;
            if(State) State.Close();
            // Whoever turns back between the knock and the answer has nothing to say goodbye with. The host would keep his place for three
            // quarters of a minute, and with four of them he might not get in again. So the answer is waited for, but not for long.
            if(manager && !NetworkServer.active)
                for(float end=Time.unscaledTime+.6f;NetworkClient.isConnecting && Time.unscaledTime<end;) yield return null;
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
            Pose? spare=null;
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
                if(Application.isPlaying && PlayerHealth.AllPlayers.Exists(other=>other && !other.IsDead && !(player && other.gameObject==player.gameObject) &&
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
                if(Physics.CheckCapsule(lower,upper,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(entry-foot,Vector3.up));
                var pose=new Pose(foot+Vector3.up*(controller.height*.5f-controller.center.y),facing);
                if(!Blocked(entry) && !Blocked(road)) return pose;
                spare??=pose;
            }
            // During play parcels, a shut gate or the cart may stand in the straight line. A free spot in the yard is enough.
            if(Application.isPlaying && State && spare.HasValue) return spare.Value;
            throw new InvalidOperationException("There is no free spot by the cabin in this world. Try another code.");
        }
    }
}
