using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using static DebtHunt.World.WorldCampaign;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // Only this shared identity replicates interactive scenery. Never spawn the scenery itself.
    // The rules live in CampaignRules. The other parts of this class: Debt, Base, Places, Items, Night.
    public sealed partial class CampaignState : NetworkBehaviour
    {
        public static CampaignState Active { get; private set; }
        public WorldExplorer session;
        public readonly SyncDictionary<string,bool> changes=new();
        // Fuel, repairs, burning fires, bites. Zero is never sent for something that was never touched.
        public readonly SyncDictionary<string,float> shared=new();
        readonly Dictionary<string,float> levels=new();
        readonly Dictionary<string,float> timers=new();
        readonly List<string> expired=new(),ticking=new();
        internal event Action<string,float> LevelChanged;
        public readonly Dictionary<string,WorldDevice> devices=new();
        readonly Dictionary<string,LootItem> spawned=new();
        readonly Dictionary<string,PlayerController> players=new();
        readonly Dictionary<string,LootItem> prefabs=new();
        WorldCampaign data;
        GameManager game;
        DayNightCycle clock;
        CampaignHunt hunt;
        CampaignScenery scenery;
        bool ownsCampaign,dirty;
        float nextSave;
        internal int DoorChangedFrame { get; private set; } = -2;
        internal WorldGrid Grid => session.Grid;
        internal GameManager Game => game;
        internal DayNightCycle Clock => clock;
        internal CampaignScenery Scenery => scenery;
        internal bool Owner => ownsCampaign;
        internal WorldCondition World { get; private set; }
        internal WorldPoi Home => Grid.locations[(int)WorldGrid.Site.Base];
        internal static bool Networked => NetworkServer.active || NetworkClient.active;
        internal static double Now => Networked ? NetworkTime.time : Time.timeAsDouble;
        internal bool Live => game && game.CurrentRunState is GameManager.RunState.Playing or GameManager.RunState.EndlessHunt;

        void Awake()
        {
            Active=this;
            CampaignToil.Forget();
            CampaignTalk.Quiet();
        }
        void OnDestroy()
        {
            NoiseSystem.OnNoiseEmitted-=Overheard;
            CloseJournal();
            if(Active==this) Active=null;
        }

        // Not the first campaign of its owner: slips, the deck of nights, the pack of the last run. Decided once, saved and known to every guest.
        internal const string SeasonedKey="seasoned";
        internal bool Seasoned => On(SeasonedKey);

        internal float Level(string id) => levels.TryGetValue(id,out float v) ? v : 0;
        internal bool On(string id) => Level(id)>.5f;

        void SetLevel(string id,float value)
        {
            if(Mathf.Approximately(Level(id),value)) return;
            levels[id]=value;
            if(isServer) shared[id]=value;
            dirty=true;
            Announce(id,value);
        }

        // On a guest's machine an exception in here would swallow the rest of the message, and those changes never come again.
        void Announce(string id,float value)
        {
            try { LevelChanged?.Invoke(id,value); }
            catch(Exception e) { Debug.LogException(e); }
        }

        // On for a while. The clock of it stays with the owner of the campaign.
        void Run(string id,float seconds)
        {
            timers[id]=seconds;
            SetLevel(id,1);
        }

        void Received(SyncIDictionary<string,float>.Operation op,string id,float value)
        {
            if(id==null) return;
            levels[id]=value;
            Announce(id,value);
        }

        public override void OnStartServer()
        {
            Initialize();
            NoiseSystem.OnNoiseEmitted+=Overheard;
        }
        public override void OnStopServer() => ownsCampaign=false; // One more frame follows, and nothing can be written any more.
        public override void OnStartClient()
        {
            if(isServer) return;
            foreach(var level in shared) levels[level.Key]=level.Value;
            Wake();
            ApplyClauses();
            foreach(var change in changes)
                if(devices.TryGetValue(change.Key,out var device)) device.Apply(change.Value);
            changes.Callback+=Changed;
            shared.Callback+=Received;
            scenery.CartAt(cartPose);
            scenery.Refresh();
        }

        void Changed(SyncIDictionary<string,bool>.Operation op,string id,bool value)
        {
            if(id!=null && devices.TryGetValue(id,out var device)) device.Apply(value);
        }

        public void Initialize()
        {
            data=Grid.Campaign;
            foreach(var mark in data.marks) levels[mark.id]=mark.value;
            BringLegacy();
            ChooseDeck();
            if(isServer) foreach(var level in levels) shared[level.Key]=level.Value;
            Wake();
            ApplyClauses();
            game.RestoreCampaign(data);
            clock.lastMorning=true;
            clock.RestoreCampaign(data);
            foreach(var id in data.open)
                if(devices.TryGetValue(id,out var device)) Set(device,true);
            hunt.Release();
            clock.OnDayStarted+=Dawn;
            clock.OnNightStarted+=Dusk;
            foreach(var site in Grid.locations)
            {
                // The base has one guaranteed starter pickup on the porch.
                if(site.kind==Kind.Base)
                {
                    Place(site.Socket("tools"),"Loot_OldTools",site.transform.TransformPoint(1.25f,0,-4.6f));
                    // The first night asks whether he dares to go out. Somebody has left him an answer.
                    Place(site.Socket("flare"),"Flare",site.transform.TransformPoint(1.72f,0,-4.5f));
                    continue;
                }
                // The big sites hold what Deal() lays out, the den its relics, a quiet place one thing somebody left.
                if(site.kind is Kind.Sawmill or Kind.Radio or Kind.Settlement or Kind.Storage) continue;
                for(int i=0;i<site.loot.Length;i++)
                    Place(site.Socket("loot/"+i),site.kind==Kind.Danger ? Relics : Roll(site,i),site.transform.TransformPoint(site.loot[i]));
            }
            foreach(var item in data.dropped) Spawn(item);
            RestoreBags();
            game.OnEconomyChanged+=Economy;
            RestoreDebt();
            RestoreMeeting();
            RestoreBase();
            RestoreBench();
            RestorePlaces();
            RestoreNight();
            RestoreTraps();
            Deal();
            PlanHazards();
            scenery.Refresh();
            // Last of all. A world that was restored only by half must never be saved over the good one.
            ownsCampaign=true;
            dirty=true;
            WatchDeeds();
        }

        // Every machine has the same list of sockets, so a new thing needs only a name and a day.
        static string Again(string socket,int day) => socket+"#"+day;

        void Dawn(int day)
        {
            // When nobody is left awake, Pass() brings them back and tells about the hours.
            if(passing || !Nobody()) CarryHome();
            LoseBags();
            FixDebt();
            // Fires, lamps and saws stop at dawn. An engine that is warming up does not care.
            foreach(var id in timers.Keys.ToArray()) if(!id.EndsWith("/run")) Expire(id);
            WorkAtDawn(day);
            BaseAtDawn();
            MorningAtDawn();
            // Yesterday's news from the radio mast.
            if(Level(Key(Kind.Radio,"mast"))<day) SetWord("radio","");
            PlacesAtDawn(day);
            FindsAtDawn(day);
            OrdersAtDawn();
            RelicsAtDawn();
            NightIsOver(day);
            SlipsAtDawn();
            DebtAtDawn(day);
            DeckAtDawn(day);
            TidyUp(true);
            data.called=!CampaignRules.IsVisit(day);
            dirty=true;
        }

        void Update()
        {
            if(ownsCampaign) Tick(Time.deltaTime);
            Keys();
            Lean();
            CampaignToil.Tick(this);
            TickHauling();
            MindTree();
            TickSandbox();
            if(clock && game && scenery) { ShowGateLamp(); Listen(); TickGoals(); }
        }

        void Tick(float dt)
        {
            TickTimers(dt);
            TickDebt();
            TickGrace(dt);
            Follow(dt);
            if(!Live) return;
            TickBunk(dt);
            TickBase(dt*clock.Haste);
            TickPlaces(dt);
            TickBench();
            TidyUp();
            TickNight(dt);
            TickMorning();
            WarnPutOut();
            TickRoad(dt);
        }

        void TickTimers(float dt)
        {
            if(timers.Count==0) return;
            expired.Clear();
            ticking.Clear();
            ticking.AddRange(timers.Keys);
            foreach(var id in ticking) if((timers[id]-=dt)<=0) expired.Add(id);
            foreach(var id in expired) Expire(id);
        }

        void Expire(string id)
        {
            timers.Remove(id);
            SetLevel(id,0);
            Expired(id);
        }

        // Messages and sounds reach everyone, also a game without a network.
        internal void Say(string text,float seconds=7)
        {
            if(passing) return;
            if(isServer) RpcSay(text,seconds);
            else CampaignHud.Say(text,seconds);
        }
        [ClientRpc] void RpcSay(string text,float seconds) => CampaignHud.Say(text,seconds);

        void Tell(GameObject actor,string text,float seconds=4)
        {
            if(passing) return;
            var to=actor ? actor.GetComponent<NetworkIdentity>().connectionToClient : null;
            if(isServer && to!=null) TargetSay(to,text,seconds);
            else if(!Networked) CampaignHud.Say(text,seconds);
        }
        [TargetRpc] void TargetSay(NetworkConnectionToClient client,string text,float seconds) => CampaignHud.Say(text,seconds);

        // Doors, voices, whistles and shots are loud on this machine only. A guest is told about those around him, for the sign on his screen.
        // His steps he knows himself.
        void Overheard(Vector3 at,float radius,string tag)
        {
            if(tag.StartsWith("Player",StringComparison.Ordinal)) return;
            foreach(var p in players.Values)
                if(p && !p.isLocalPlayer && p.connectionToClient!=null && (p.transform.position-at).sqrMagnitude<14*14)
                    TargetNoise(p.connectionToClient,at,radius,tag);
        }
        [TargetRpc] void TargetNoise(NetworkConnectionToClient client,Vector3 at,float radius,string tag) => CampaignHud.Noise(at,radius,tag);

        internal void Sound(string clip,Vector3 position,float volume=1,float range=40)
        {
            if(passing) return;
            if(isServer) RpcSound(clip,position,volume,range);
            else SoundHere(clip,position,volume,range);
        }
        [ClientRpc] void RpcSound(string clip,Vector3 position,float volume,float range) => SoundHere(clip,position,volume,range);

        // Some of what is heard can also be seen.
        void SoundHere(string clip,Vector3 position,float volume,float range)
        {
            CampaignAutotest.Rang(clip);
            CampaignSound.At(clip,position,volume,range);
            if(clip=="tins" && scenery) scenery.Rattle(position);
            if(clip is "bench_crack" or "bench_miss" && scenery) scenery.BenchCracks();
            if(clip is not ("door_hit" or "door_break")) return;
            ShutDoorNear(position,2.5f)?.Shudder(volume);
            if(!scenery) return;
            scenery.Jolt(position,volume);
            scenery.ShakeTower(position,clip=="door_break");
        }

        // --- before it begins ------------------------------------------------------------------------------------------

        // What takes long is done in slices while the loading screen lives, and nothing of the game runs yet: no day, no player, no network,
        // nothing that could be saved. The host and the lonely one go on with Initialize, a guest with OnStartClient.
        internal static readonly object Pause=new();        // nothing to do in this picture any more
        internal float Prepared { get; private set; }       // 0 to 1, for the bar
        internal IEnumerable<object> Prepare(bool owner)
        {
            Physics.SyncTransforms();
            foreach(var step in Bind())
            {
                Prepared+=((owner ? .3f : 1)-Prepared)*.03f;
                yield return step;
            }
            if(!owner) yield break;
            hunt=gameObject.AddComponent<CampaignHunt>();
            float from=Prepared;
            foreach(var step in Settling()) yield return step;
            hunt.Learn(this);
            yield return Pause;
            foreach(var step in SurveyAll()) { Prepared=Mathf.Lerp(from,.9f,hunt.Learned); yield return step; }
            while(hunt.Learned<1) { Prepared=Mathf.Lerp(from,.9f,hunt.Learned); yield return Pause; }
            foreach(var step in hunt.Explore()) { Prepared+=(1-Prepared)*.03f; yield return step; }
            Prepared=1;
        }

        // Goods and the wolf's paths go by rays. Before the first of them every body that was put up has to be known to the physics.
        IEnumerable<object> Settling()
        {
            for(int turn=0;;turn++)
            {
                Physics.SyncTransforms();
                var there=new HashSet<Collider>(Physics.OverlapBox(Vector3.zero,new Vector3(Grid.size,2000,Grid.size),Quaternion.identity,~0,QueryTriggerInteraction.Collide));
                int placed=0,missing=0;
                string first="";
                foreach(var body in Grid.GetComponentsInChildren<Collider>())
                {
                    if(!body.enabled) continue;
                    placed++;
                    if(there.Contains(body)) continue;
                    if(missing++==0) first=body.name;
                }
                if(missing==0) { if(turn>0) Debug.LogWarning($"All {placed} bodies stand after {turn} pictures"); yield break; }
                if(turn==0) Debug.LogWarning($"{missing} of {placed} bodies are not there yet, first {first}");
                if(turn==200) { Debug.LogError($"{missing} of {placed} bodies never came, first {first}"); yield break; }
                yield return Pause;
            }
        }

        // Before the forest goes. The other threads still read it.
        internal void Forget() { if(hunt) hunt.Forget(); }

        void Wake()
        {
            if(!bound) foreach(var _ in Bind()) { }
            enabled=Begun=true;
            foreach(var device in devices.Values) device.Begin();
            scenery.Wake();
            BindDeck();
            scenery.Carve();
            if(scenery.Doorpost) Offer(scenery.Doorpost.gameObject,Home,"doorpost",UseType.Doorpost);
        }

        internal bool Begun { get; private set; }
        bool bound;
        IEnumerable<object> Bind()
        {
            game=GetComponent<GameManager>();
            game.fixedDebt=true;
            clock=GetComponent<DayNightCycle>();
            World=CampaignRules.Condition(Grid.recipe.Stream(WorldRecipe.Domain.Condition));
            foreach(var entry in CoopCatalogue.Load().identities)
                if(entry.prefab.TryGetComponent<LootItem>(out var loot)) prefabs[entry.prefab.name]=loot;
            if(CampaignAutotest.Wanted) CampaignAutotest.StandIn(prefabs);
            scenery=gameObject.AddComponent<CampaignScenery>();
            scenery.enabled=false;
            yield return null;
            foreach(var step in scenery.Build(this)) yield return step;
            foreach(var site in Grid.locations)
            {
                int chest=0,door=0;
                WorldDevice Add(Transform t,string key,UseType action,bool register=true)
                {
                    var d=t.gameObject.AddComponent<WorldDevice>();
                    d.id=site.Socket(key);
                    d.state=this;
                    d.action=action;
                    d.site=site;
                    if(register) devices.Add(d.id,d);
                    return d;
                }
                foreach(var t in site.GetComponentsInChildren<Transform>())
                {
                    if(site.kind==Kind.Base && t.name=="RepairBench") Add(t,"sale",UseType.Sale);
                    if(site.kind==Kind.Base && t.name=="TrestleTable") Add(t,"pay",UseType.Payment);
                    if(site.kind==Kind.Base && t.name=="CabinDoor")
                    {
                        var d=Add(t,"door",UseType.Door);
                        // Open it lies flat along the inner front wall, between the frame and the end of the bench. Standing in the room it was in
                        // everybody's way to the bench. Not a full half turn: that has two ways round, and one goes through the porch.
                        d.Door(new Vector3(0,.11f,2.8f),Quaternion.identity,null,new Pose(new Vector3(-1.73f,.11f,2.5f),Quaternion.Euler(0,179,0)));
                        d.Apply(false);
                    }
                    if(site.kind is not (Kind.Base or Kind.Shelter) && t.name=="WoodenCrate") Add(t,"crate/"+chest++,UseType.Chest);
                    if(t.name!="KitPortal") continue;
                    var leaves=t.parent.Cast<Transform>().Where(l=>l.name=="KitLeaf" &&
                        Vector3.Distance(l.position,t.position)<1.6f).OrderBy(l=>l.localPosition.x).ToArray();
                    if(leaves.Length!=2) continue;
                    // The houses were built with the free edge of every open leaf at the frame. Half a turn, and it swings by its hinges.
                    foreach(var l in leaves) l.localRotation*=Quaternion.Euler(0,180,0);
                    string key="door/"+door++;
                    var left=Add(leaves[0],key,UseType.Door);
                    var right=Add(leaves[1],key,UseType.Door,false);
                    left.Door(t.localPosition-Vector3.right*.49f,t.localRotation,right);
                    right.Door(t.localPosition+Vector3.right*.49f,t.localRotation);
                    left.Apply(false);
                }
                yield return null;
            }
            BindPlaces();
            yield return null;
            BindSiege();
            BindGateLamp();
            BindSlips();
            BindTransport();
            bound=true;
        }

        // One more thing to use. Its id depends on the place alone, so every machine agrees on it.
        internal WorldDevice Offer(GameObject target,WorldPoi site,string key,UseType action)
        {
            if(!target) return null;
            // A small place has handles of its own. A box around all of it would lie in front of what falls out.
            if(action!=UseType.Spot && !target.GetComponent<Collider>()) Cover(target);
            var d=target.AddComponent<WorldDevice>();
            d.id=site.Socket(key);
            d.state=this;
            d.action=action;
            d.site=site;
            devices.Add(d.id,d);
            return d;
        }

        public void Use(string id,GameObject actor)
        {
            if(CampaignToil.On || CampaignToil.Ended==Time.frameCount || Rises(actor)) return; // Both hands are busy.
            used=Time.frameCount;
            if(id!=null && devices.TryGetValue(id,out var device) && (Busy(actor,device) || UseLocally(device,actor))) return;
            if(gateLamp && id==gateLamp.id && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) id=KeepLamp;
            if(!NetworkClient.active) { Execute(id,actor); return; }
            var hand=actor.GetComponent<PlayerInventory>().SelectedItem;
            CmdUse(id,hand ? hand.netId : 0);
        }

        // The hand may have changed while the key press travelled. What he saw is what he meant.
        [Command(requiresAuthority=false)]
        void CmdUse(string id,uint hand,NetworkConnectionToClient sender=null)
        {
            if(!sender?.identity || !sender.identity.TryGetComponent<PlayerInventory>(out var inv)) return;
            var held=inv.SelectedItem;
            if((held ? held.netId : 0)==hand) Execute(id,sender.identity.gameObject);
        }

        // Large things are used from their edge, not from the middle.
        static bool Near(GameObject actor,WorldDevice device,float reach=3.4f)
        {
            var from=actor.transform.position+Vector3.up;
            if(device.action==UseType.Spot) reach=8;
            if(Vector3.Distance(from,device.transform.position)<reach) return true;
            return device.TryGetComponent<Collider>(out var c) && c.enabled && c.bounds.SqrDistance(from)<reach*reach;
        }

        internal float Patience=.45f; // Between two uses of one thing. The self-test sets it to 0.

        void Execute(string id,GameObject actor)
        {
            bool keep=id==KeepLamp;
            if(keep && gateLamp) id=gateLamp.id;
            if(!ownsCampaign || id==null || !devices.TryGetValue(id,out var device) || !device || !actor || !Live ||
                actor.GetComponent<PlayerHealth>().IsDead) return;
            // Some things have several handles with one id. The one in reach counts.
            if(!Near(actor,device)) device=handles.Find(d=>d && d.id==id && Near(actor,d));
            // Several people lie down on one bunk. The pause is only for the one who already lies there.
            if(!device || Time.unscaledTime<device.ready && !(device.action==UseType.Bunk && !Lies(actor.transform))) return;
            // A hasty second press, or a friend's at the same moment, would act on a hand or a box that has just changed.
            device.ready=Time.unscaledTime+Patience;
            Stirred(actor);
            switch(device.action)
            {
                case UseType.GateLamp: DecideLamp(actor,keep); break;
                case UseType.Payment: PayIn(actor); break;
                case UseType.Sale: UseBench(actor); break;
                case UseType.Door: UseDoor(device,actor); break;
                case UseType.Chest:
                    if(device.opened) return;
                    var point=device.GetComponent<Collider>().bounds;
                    Place(id+"/contents",Roll(device.site,100+int.Parse(id.Substring(id.LastIndexOf('/')+1))),
                        point.center+Vector3.up*(point.extents.y+.08f)+device.transform.right*.25f);
                    Set(device,true);
                    Sound("crate",point.center,.8f,18);
                    break;
                default: UsePlace(device,actor); break;
            }
            dirty=true;
        }

        void Set(WorldDevice device,bool value)
        {
            device.Apply(value);
            if(device.action==UseType.Door) DoorChangedFrame=Time.frameCount;
            if(isServer) changes[device.id]=value;
            if(value && !data.open.Contains(device.id)) data.open.Add(device.id);
            else if(!value) data.open.Remove(device.id);
        }

        // Crates, containers, quiet places: what the bench eats, and junk. The money is heavy and stands in the open.
        string Roll(WorldPoi site,int index)
        {
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Loot,(int)site.kind,index));
            return CampaignRules.Crated(rng.Next(100),rng.Next(6));
        }

        LootItem Place(string id,string prefab,Vector3 floor,int count=1)
        {
            if(data.collected.Contains(id) || spawned.ContainsKey(id)) return null;
            if(!prefabs.TryGetValue(prefab,out var model))
            {
                Debug.LogError("No network item "+prefab);
                return null;
            }
            // The marks hang a hand's breadth over ground and furniture. The ray starts low, inside the cup that stands on some of them.
            if(Physics.Raycast(floor+Vector3.up*.02f,Vector3.down,out var under,.3f,~0,QueryTriggerInteraction.Ignore) &&
                !under.collider.GetComponentInParent<LootItem>()) floor=under.point;
            return Spawn(new Item {id=id,prefab=prefab,count=count,mended=InitialFault(prefab,id),position=floor+Vector3.up*Rest(model)});
        }

        // From the ground to the pivot of a thing. A mushroom stands on its pivot, the others have it in the middle.
        // Their scale is 1, only on the way into a hand it is smaller for a moment.
        internal static float Rest(LootItem thing)
        {
            if(thing.GetComponent<SphereCollider>()) return 0;
            var box=thing.GetComponent<BoxCollider>();
            return box ? box.size.y*.5f-box.center.y+.015f : .195f;
        }

        // Not half in a cup or in the leg of a chair: the nearest free spot beside it, on this side of the wall.
        static readonly Collider[] crowd=new Collider[12];
        internal static Vector3 Clear(Vector3 floor,LootItem thing)
        {
            var box=thing.GetComponent<BoxCollider>();
            if(!box) return floor;
            // Free whichever way round it comes to lie.
            float wide=Mathf.Max(.02f,Mathf.Max(box.size.x,box.size.z)*.5f-.03f),high=box.size.y*.5f;
            var half=new Vector3(wide,Mathf.Max(.02f,high-.03f),wide);
            bool Free(Vector3 at)
            {
                int n=Physics.OverlapBoxNonAlloc(at+Vector3.up*(high+.015f),half,crowd,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)
                    if(crowd[i] is not TerrainCollider && !crowd[i].GetComponentInParent<LootItem>() && !crowd[i].GetComponentInParent<PlayerHealth>()) return false;
                return true;
            }
            if(Free(floor)) return floor;
            for(int ring=1;ring<=5;ring++)
                for(int k=0;k<8;k++)
                {
                    var to=floor+Quaternion.Euler(0,k*45+ring*22,0)*Vector3.forward*(ring*.15f);
                    if(Physics.Linecast(floor+Vector3.up*.25f,to+Vector3.up*.25f,~0,QueryTriggerInteraction.Ignore)) continue;
                    if(!Physics.Raycast(to+Vector3.up*.3f,Vector3.down,out var under,1.3f,~0,QueryTriggerInteraction.Ignore) || under.normal.y<.7f) continue;
                    if(Free(under.point)) return under.point;
                }
            return floor;
        }

        // The ground under a thing: how far it leans.
        internal static Quaternion Slope(Vector3 at) =>
            Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var under,1.2f,~0,QueryTriggerInteraction.Ignore) && under.normal.y>.75f
                ? Quaternion.FromToRotation(Vector3.up,under.normal) : Quaternion.identity;

        // Slope() calls a cliff level, because nothing leans that far. So it cannot tell where something may be put down.
        internal static bool Steep(Vector3 at) =>
            !Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var under,1.2f,~0,QueryTriggerInteraction.Ignore) || under.normal.y<.9f;

        // Out in the forest things lie any way round and flat on the slope. Indoors they lie along the board that carries them.
        static Quaternion Lie(LootItem model,Vector3 at,string id)
        {
            var rng=new System.Random(Animator.StringToHash(id));
            float any=rng.Next(360);
            if(!Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var under,1.2f,~0,QueryTriggerInteraction.Ignore)) return Quaternion.Euler(0,any,0);
            bool plant=model.GetComponent<SphereCollider>();
            var lean=plant || under.normal.y<.75f ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up,under.normal);
            if(plant || under.collider is TerrainCollider) return lean*Quaternion.Euler(0,any,0);
            var board=under.collider.transform;
            var wide=under.collider switch
            {
                BoxCollider b => Vector3.Scale(b.size,board.lossyScale),
                MeshCollider {sharedMesh: not null} m => Vector3.Scale(m.sharedMesh.bounds.size,board.lossyScale),
                _ => Vector3.one
            };
            var box=model.GetComponent<BoxCollider>();
            bool across=box && box.size.x>box.size.z != Mathf.Abs(wide.x)>Mathf.Abs(wide.z);
            return lean*Quaternion.Euler(0,board.eulerAngles.y+(across ? 90 : 0)+rng.Next(-9,10)+(rng.Next(2)==0 ? 180 : 0),0);
        }

        // Things that appear during play carry a running number instead of a socket.
        LootItem Give(string prefab,Vector3 floor,int count=1,int mended=0)
        {
            string id="made/"+(++data.made);
            data.Take(id);
            return Spawn(new Item {id=id,prefab=prefab,count=count,mended=mended,position=floor+Vector3.up*Rest(prefabs[prefab])});
        }

        LootItem Spawn(Item item)
        {
            if(!prefabs.TryGetValue(item.prefab,out var model))
            {
                Debug.LogError("No network item "+item.prefab);
                return null;
            }
            // What is heavy stands as somebody has put it. The rest lies as it likes.
            var loot=Instantiate(model,item.position,CampaignRules.Heavy(item.prefab) ? (OnPorch(Home.transform.InverseTransformPoint(item.position)) ? Quaternion.identity : Slope(item.position))*Quaternion.Euler(0,item.turn,0) : Lie(model,item.position,item.id));
            loot.name=item.prefab;
            loot.Sold+=()=>spawned.Remove(item.id);
            loot.stackCount=item.count;
            loot.mended=item.mended;
            loot.ConditionChanged(0,item.mended);
            spawned.Add(item.id,loot);
            if(isServer) NetworkServer.Spawn(loot.gameObject);
            return loot;
        }

        public void Enter(string key,PlayerController player,Perk perk=Perk.None,string name="")
        {
            var inv=player.GetComponent<PlayerInventory>();
            players.Add(key,player);
            perks[player]=perk;
            player.GetComponent<PlayerFlashlight>().Filter(perk==Perk.RedFilter);
            Introduce(player,name);
            // A host hears of a death twice, once as the owner and once as a client.
            var health=player.GetComponent<PlayerHealth>();
            health.OnPlayerDied+=()=> { if(health.IsDead && fallen.Add(health)) Fell(health); };
            health.OnPlayerRespawned+=()=>fallen.Remove(health);
            var saved=data.survivors.Find(p=>p.key==key);
            if(saved==null)
            {
                data.survivors.Add(new Survivor { key=key });
                string gift=perk==Perk.SpareCanister ? "Canister" : perk==Perk.FirstAid ? "Medkit" : null;
                if(gift!=null) inv.ServerTryAddItem(Give(gift,player.transform.position),0,out _);
            }
            else
            {
                SetLevel(BiteId(player),saved.bite);
                if(saved.hearts==0) fallen.Add(health);
                health.RestoreHearts(saved.hearts);
                Rejoin(key,health,saved);
                player.GetComponent<PlayerFlashlight>().SetOn(saved.light,false);
                // Before the things: some of them lie in it.
                if(saved.backpack) inv.ServerGiveBackpack();
                foreach(var item in saved.items)
                {
                    item.position=player.transform.position;
                    var held=Spawn(item);
                    if(held) inv.ServerTryAddItem(held,item.slot,out _);
                }
                inv.SelectSlot(saved.selected);
                if(isServer && player.connectionToClient!=null) TargetSlot(player.connectionToClient,saved.selected);
            }
            inv.OnInventoryChanged+=InventoryChanged;
            // Whoever comes in the dark has not heard what was said at dusk.
            if(clock.IsNight && game.CurrentRunState==GameManager.RunState.Playing) Tell(player.gameObject,DuskText(clock.CurrentDay),10);
            dirty=true;
        }

        readonly HashSet<PlayerHealth> fallen=new();

        [TargetRpc]
        void TargetSlot(NetworkConnectionToClient client,int slot)
        {
            if(NetworkClient.localPlayer) NetworkClient.localPlayer.GetComponent<PlayerInventory>().SelectSlot(slot);
        }

        void InventoryChanged()
        {
            foreach(var pair in spawned)
                if(!pair.Value || pair.Value.IsInInventory) data.Take(pair.Key);
            dirty=true;
        }

        void Economy(int money,int debt) => dirty=true;

        public void Depart(string key)
        {
            if(!players.TryGetValue(key,out var actor)) return;
            if(!actor) { players.Remove(key); return; } // Otherwise nobody could come back under this name.
            actor.GetComponent<PlayerInventory>().ServerLetFall();
            SaveNow();
            players.Remove(key);
            perks.Remove(actor);
            LetGo(actor);
            SetLevel(BiteId(actor),0);
            Say(NameOf(actor.gameObject)+" left. Their things come back when they do.",5);
            hunt.Players(Mathf.Max(1,players.Count));
            var inv=actor.GetComponent<PlayerInventory>();
            inv.OnInventoryChanged-=InventoryChanged;
            foreach(var item in data.survivors.Find(s=>s.key==key).items)
                if(spawned.Remove(item.id,out var held) && held) NetworkServer.Destroy(held.gameObject);
        }

        static Item Record(string id,LootItem item,int slot=-1) =>
            new Item {id=id,prefab=item.name,position=item.transform.position,slot=slot,count=item.StackCount,mended=item.mended,turn=item.transform.eulerAngles.y};

        public void SaveNow()
        {
            if(!ownsCampaign || closed || !game || !clock || Sandbox) return;
            data.balance=game.CurrentMoney;
            data.debt=game.TargetDebt;
            data.paid=game.IsDebtPaid;
            data.state=game.CurrentRunState;
            data.day=clock.CurrentDay;
            data.night=clock.IsNight;
            data.permanent=clock.IsPermanentNight;
            data.progress=clock.PhaseProgress;
            data.paidIn=paidIn;
            data.strikes=strikes;
            data.waited=Visit==Call.Waiting ? Mathf.Max(.1f,CallTime) : 0;
            data.fuel=fuel;
            data.cart=CartNow;
            data.news=Word("radio");
            data.bench=Word(OnBench);
            SaveCargo();
            KeepSiege();
            data.marks.Clear();
            foreach(var level in levels)
                if(level.Value!=0 && !timers.ContainsKey(level.Key) && !level.Key.StartsWith("bite/") && !level.Key.StartsWith(LieKey))
                    data.marks.Add(new Mark {id=level.Key,value=level.Value});
            // A saw that was paid for keeps howling and a fire keeps burning. An engine has to be started again.
            data.running.Clear();
            foreach(var timer in timers)
                if(!timer.Key.EndsWith("/run")) data.running.Add(new Mark {id=timer.Key,value=timer.Value});
            var carried=new HashSet<string>();
            laid.Clear();
            laidOn.Clear();
            foreach(var pair in players)
            {
                var actor=pair.Value;
                if(!actor) continue;
                // What is in his arms is written down as lying before him. So it waits there for everybody, whether he comes back or not.
                if(actor.GetComponent<PlayerInventory>().Carried is LootItem heavy && heavy)
                {
                    Laid_(actor,heavy,out var spot,out var way);
                    laid[heavy]=(spot,way.eulerAngles.y);
                }
                var profile=data.survivors.Find(s=>s.key==pair.Key);
                profile.hearts=actor.GetComponent<PlayerHealth>().CurrentHearts;
                profile.light=actor.GetComponent<PlayerFlashlight>().IsOn;
                profile.bite=(int)Level(BiteId(actor));
                var inv=actor.GetComponent<PlayerInventory>();
                profile.selected=inv.Pocket;
                profile.backpack=inv.HasBackpack;
                SaveStand(profile,actor);
                profile.items.Clear();
                for(int i=0;i<PlayerInventory.SlotCount;i++)
                {
                    var item=inv.GetSlot(i);
                    if(!item) continue;
                    var id=spawned.FirstOrDefault(x=>x.Value==item).Key;
                    if(id==null || !carried.Add(id)) continue;
                    data.Take(id);
                    profile.items.Add(Record(id,item,i));
                }
            }
            // An id may stand in the file only once, otherwise the campaign cannot be opened again.
            foreach(var absent in data.survivors)
                foreach(var item in absent.items) carried.Add(item.id);
            SaveBags(carried);
            data.dropped.Clear();
            foreach(var pair in spawned)
            {
                // Mushrooms that went into a stack have no body any more. They must not grow back after loading.
                if(!pair.Value)
                {
                    if(pair.Key.StartsWith("forage/",StringComparison.Ordinal)) data.Take(pair.Key);
                    continue;
                }
                if(carried.Contains(pair.Key) || pair.Value is FlareItem {Burning:true}) continue;
                if(data.collected.Contains(pair.Key) || pair.Key.Contains("/contents") || pair.Key.Contains('#') || pair.Key.StartsWith(RelicKey,StringComparison.Ordinal))
                {
                    var record=Record(pair.Key,pair.Value);
                    if(laid.TryGetValue(pair.Value,out var put)) (record.position,record.turn)=put;
                    data.dropped.Add(record);
                }
            }
            try
            {
                // In the middle of the game nobody waits for a file: LateUpdate comes back soon. Only the last word has to be patient.
                Write(session.SavePath,data.Save(),closing ? Patience : 0);
                dirty=false;
                troubled=false;
                heldSince=-1;
            }
            catch(Exception e) when(!closing && Passing(e) && Held()) { dirty=true; }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException)
            {
                Debug.LogError("Campaign save failed: "+e.Message);
                if(!troubled) Say("The game could not be saved: "+e.Message,12);
                troubled=true;
            }
        }
        readonly Dictionary<LootItem,(Vector3 at,float turn)> laid=new();
        bool troubled, closed, closing;
        float heldSince=-1;
        // True during the first second in which the file belongs to somebody else.
        bool Held()
        {
            if(heldSince<0) heldSince=Time.unscaledTime;
            return Time.unscaledTime-heldSince<WorldCampaign.Patience;
        }

        // The last word before the host takes the world apart. What happens after it must not reach the file.
        internal void Close()
        {
            closing=true;
            SaveNow();
            closed=true;
        }

        void LateUpdate()
        {
            if(!ownsCampaign || Time.unscaledTime<nextSave) return;
            if(dirty || Time.unscaledTime>=nextSave+9)
            {
                SaveNow();
                nextSave=Time.unscaledTime+(heldSince>=0 && Held() ? .2f : 1);
            }
        }

        void OnApplicationQuit() => Close();
    }
}
