using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

// The errands on which the night sends him: to a gate, at the wire, for a thing, away with it. The campaign gives the orders through these
// calls, he does the rest. Whoever stands in his way, a trap, a flare or a wound end an errand; then Directed is false and he may be sent again.
public partial class WerewolfAI
{
    [SyncVar] private Vector3 jawsFrom;    // where it lay. Set before the next line, so both arrive together.
    [SyncVar] private string jaws = "";   // what he carries: prefab|mended. Every machine hangs the picture of it into his mouth.
    [SyncVar] private Vector3 bed;        // where he sleeps by day, for the ravens and the glasses of every player

    private const float CarrySpeed = 5.6f, Shies = 4f;

    private Vector3 errand, errandGoal, awayTo;
    private string errandWord;
    private bool fetches, seized, carries, told; // fetches: still under way to a thing, also while he breaks a door for it
    private float errandTimer, looksAgain;
    private Vector3 denHome;
    private bool denKnown;

    /// <summary>He is doing what the campaign has told him.</summary>
    internal bool Directed => fetches || currentState is WerewolfState.Prowling or WerewolfState.Leaping or WerewolfState.Recoiling
        or WerewolfState.Fetching or WerewolfState.Seizing or WerewolfState.Carrying;

    /// <summary>The quiet one of two. He is after the goods: whoever keeps three meters from his way and from what he wants is let alone.</summary>
    internal bool thief;
    private const float Aside = 3f;
    private bool InHisWay(Vector3 p) => Vector3.Distance(p, transform.position) <= Aside ||
        (fetches && Flat(p - errand) <= Aside && Flat(errand - transform.position) <= 8f);

    // Before every bite in the yard he can be heard for two seconds, from where he is.
    private const float Fair = 2f;
    private float warnedAt = -99f;
    private bool holds;
    private void Warn()
    {
        if (Time.time - warnedAt > 10f) warnedAt = Time.time;
    }
    private bool TooSoon(Vector3 prey) => den != null && Time.time < warnedAt + Fair && den.AtHome(prey);
    // Coming in at a gate that is torn already he has no sign. So he says it now.
    internal void Growls()
    {
        warnedAt = Time.time;
        BroadcastSound(SoundGrowl, 1f);
    }

    // He has torn the gate and stands in the gap. For that moment he has eyes for nobody.
    private float haltsUntil;
    internal bool Halted => Time.time < haltsUntil;
    internal void Halts(float seconds)
    {
        haltsUntil = Time.time + seconds;
        BroadcastSound(SoundGrowl, 1f);
    }

    /// <summary>A blow that costs no heart.</summary>
    internal void Blow(Vector3 at)
    {
        RotateTowardsPosition(at, 30f);
        BroadcastSound(SoundSnarl, 1f);
        TriggerAttackAnimation();
    }

    /// <summary>Where the noise was that he goes after.</summary>
    internal bool Seeks(out Vector3 at)
    {
        at = heardAt;
        return currentState == WerewolfState.Investigate && seeks;
    }
    private Vector3 heardAt;
    private bool seeks;
    internal float TestWarned => Time.time - warnedAt;

    internal string InJaws => jaws ?? "";
    internal void TestJaws(string word) => jaws = word;
    internal bool TestSquints => squints;
    internal Transform TestHeld => held3D;

    /// <summary>Where he sleeps, on every machine. Zero: not known yet.</summary>
    internal static Vector3 BedPlace
    {
        get
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && All[i].bed != Vector3.zero) return All[i].bed;
            return Vector3.zero;
        }
    }

    // He listens to nobody while he is after somebody, dazed, beaten, or has just bitten.
    private bool Free => IsAuthoritative && den != null && !isDead && !beaten && !resting && agent != null && agent.enabled && agent.isOnNavMesh &&
        currentState is WerewolfState.Patrol or WerewolfState.Investigate or WerewolfState.Search or WerewolfState.Prowling
            or WerewolfState.Leaping or WerewolfState.Recoiling or WerewolfState.Fetching or WerewolfState.Seizing;

    // --- to a place, and look in ---

    /// <summary>He goes there, stands and looks in. False: he has other things to do now, ask again.</summary>
    internal bool Prowl(Vector3 at, bool runs = false, bool strolls = false)
    {
        if (!Free)
            return false;
        hurries = runs;
        idly = strolls;
        if (currentState == WerewolfState.Prowling && (errand - at).sqrMagnitude < 0.25f)
            return true;
        if (currentState is WerewolfState.Leaping or WerewolfState.Recoiling) // First he lands.
            return false;
        fetches = false;
        errand = at;
        GoProwling(SampleNavMeshPoint(at, 4f, at));
        return true;
    }

    private void GoProwling(Vector3 goal)
    {
        errandGoal = goal;
        currentState = WerewolfState.Prowling;
        arrivedAtDestination = false;
        SyncNetworkVariables();
        agent.isStopped = false;
        pace = ProwlPace();
        SetDestinationSafe(errandGoal);
    }

    // From far away he gallops, the last thirty meters he walks. Between the two no gait is his own.
    private bool hurries, idly; // Round to another gate he runs, too. Up and down before it he takes his time.
    private float ProwlPace() => (idly ? 1.7f : Flat(errandGoal - transform.position) > (hurries ? 8f : 32f) ? 7.3f : 4.2f) * senses.speed;

    private static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    internal bool Reached(Vector3 at, float within = 2f)
    {
        if (currentState is not (WerewolfState.Prowling or WerewolfState.Patrol or WerewolfState.Investigate or WerewolfState.Search))
            return false;
        return Flat(at - transform.position) <= within || (currentState == WerewolfState.Prowling && arrivedAtDestination && (errand - at).sqrMagnitude < 0.25f);
    }

    private void UpdateProwling()
    {
        if (TryDetectAnyPlayer(out PlayerHealth detected, out string reason) && !den.Barred(detected.transform.position))
        {
            Notice(detected, reason);
            return;
        }
        if (agent.pathPending)
            return;
        if (!arrivedAtDestination)
        {
            pace = ProwlPace();
            if (!ReachedGoal(0.8f))
                return;
            arrivedAtDestination = true;
            agent.isStopped = true;
        }
        PlayerHealth near = FindNearestAlivePlayer(transform.position);
        bool sees = near != null && Flat(near.transform.position - transform.position) < 40f && !den.Housed(near.transform.position);
        RotateTowardsPosition(sees ? near.transform.position : den.Home, 4f);
    }

    // --- at the wire ---

    /// <summary>A run, a leap at the wire, sparks, and it throws him back. Then he stands some steps off and looks in.</summary>
    internal bool Touch(Vector3 wire)
    {
        if (!Free || currentState is WerewolfState.Leaping or WerewolfState.Recoiling)
            return false;
        fetches = false;
        errand = wire;
        currentState = WerewolfState.Leaping;
        arrivedAtDestination = false;
        errandTimer = 0f;
        bangSwung = false;
        SyncNetworkVariables();
        agent.isStopped = false;
        pace = ChaseSpeed;
        Vector3 off = OutOf(wire);
        SetDestinationSafe(SampleNavMeshPoint(wire + off * 1.4f, 2.5f, transform.position));
        BroadcastSound(SoundSnarl, 0.9f);
        return true;
    }

    // Away from the cabin, seen from the wire.
    private Vector3 OutOf(Vector3 wire)
    {
        Vector3 off = wire - den.Home;
        off.y = 0f;
        return off.sqrMagnitude > 0.01f ? off.normalized : -transform.forward;
    }

    private void UpdateLeaping()
    {
        errandTimer += Time.deltaTime;
        float far = Flat(errand - transform.position), v = motion.magnitude;
        // Up to the leap he runs, and the wire comes toward him while he is in the air: the claws need a third of a second.
        if (!bangSwung && far < Mathf.Max(2.6f, 1.9f + v * 0.3f))
        {
            bangSwung = true;
            TriggerAttackAnimation();
            errandTimer = 0f;
        }
        if (far < 7f)
            RotateTowardsPosition(errand, 9f);
        if (!(bangSwung && (far < 1.9f || errandTimer > 0.34f)) && errandTimer < 4f)
            return;
        if (far > 4f) // He has not got there at all.
        {
            EnterPatrol();
            return;
        }

        Vector3 off = OutOf(errand);
        den.Spark(errand);
        fenceCooldown = 4f;
        exposedTimer = Mathf.Max(exposedTimer, 0.8f); // Time for one spear.
        TriggerHitAnimation(errand);
        BroadcastSound(SoundStun, 0.8f);
        currentState = WerewolfState.Recoiling;
        errandTimer = 1.65f; // until he is up again
        agent.ResetPath();
        agent.isStopped = true;
        motion = off * 4.6f;
        skid = 7f;
        SyncNetworkVariables();
    }

    /// <summary>A lamp in his eyes: head aside, a paw before the eyes, two steps back.</summary>
    internal void Dazzled(Vector3 lamp)
    {
        if (!Free || currentState is WerewolfState.Leaping or WerewolfState.Recoiling)
            return;
        Vector3 off = transform.position - lamp;
        off.y = 0f;
        off = off.sqrMagnitude > 0.01f ? off.normalized : -transform.forward;
        fetches = false;
        errand = transform.position - OutOf(transform.position) * Shies; // When he has caught himself he stands where he is.
        squints = true;
        currentState = WerewolfState.Recoiling;
        arrivedAtDestination = false;
        errandTimer = 0.9f;
        agent.ResetPath();
        agent.isStopped = true;
        motion = off * 0.8f;
        skid = 0.1f; // He does it himself, step by step. UpdateRecoiling() drives him.
        SyncNetworkVariables();
    }

    [SyncVar] private bool squints; // a lamp in his eyes, for the body on every machine
    /// <summary>The light is on his face. He shows it at once, long before he has had enough of it.</summary>
    internal void Squint(bool on)
    {
        if (squints == on || !IsAuthoritative || (!on && currentState == WerewolfState.Recoiling))
            return;
        squints = on;
        if (on)
            BroadcastSound(SoundSnarl, 0.7f);
    }

    // Between two walks along the wire he has his nose on the ground every other time. Every machine counts for itself.
    private float stoodStill;
    private int stands;
    private bool Sniffs()
    {
        if (smoothedSpeed > 0.4f)
        {
            if (stoodStill > 0.5f) stands++;
            stoodStill = 0f;
            return false;
        }
        stoodStill += Time.deltaTime;
        return !squints && (stands & 1) == 1 && stoodStill is > 0.15f and < 2f;
    }

    private void UpdateRecoiling()
    {
        errandTimer -= Time.deltaTime;
        if (squints)
        {
            Vector3 back = transform.forward * -1.9f;
            motion = Vector3.MoveTowards(motion, errandTimer > 0.3f ? back : Vector3.zero, 7f * Time.deltaTime);
        }
        if (errandTimer > 0f)
            return;
        squints = false;
        Vector3 wire = errand;
        GoProwling(SampleNavMeshPoint(wire + OutOf(wire) * Shies, 3f, transform.position));
    }

    // --- for a thing ---

    /// <summary>To the thing, through a torn gate and a broken door, too. A shut door on the way he breaks first. Then den.Seized.</summary>
    internal bool Fetch(Vector3 at, string word)
    {
        if (!Free || currentState is WerewolfState.Leaping or WerewolfState.Recoiling or WerewolfState.Seizing)
            return false;
        if (currentState == WerewolfState.Fetching && errandWord == word && (errand - at).sqrMagnitude < 0.25f)
            return true;
        errand = at;
        errandWord = word ?? "";
        GoFetching();
        return true;
    }

    private void GoFetching()
    {
        fetches = true;
        stares = 0f;
        seized = carries = false;
        currentState = WerewolfState.Fetching;
        arrivedAtDestination = false;
        errandTimer = 0f;
        SyncNetworkVariables();
        errandGoal = Before(errand);
        agent.isStopped = false;
        pace = InvestigateSpeed;
        SetDestinationSafe(errandGoal);
    }

    // A place from which his muzzle reaches it, on the same side of the wall.
    private Vector3 Before(Vector3 thing)
    {
        bool housed = den.Housed(thing);
        Vector3 best = thing;
        float least = float.MaxValue;
        for (int i = 0; i < 24; i++)
        {
            Vector3 p = thing + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (i < 12 ? 1f : 1.7f);
            // It may lie on a table. He stands on the floor.
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) && !NavMesh.SamplePosition(p - Vector3.up, out hit, 1.2f, NavMesh.AllAreas) || den.Housed(hit.position) != housed)
                continue;
            float far = Flat(hit.position - thing), cost = Mathf.Abs(far - 1f) * 3f + Vector3.Distance(hit.position, transform.position) * 0.1f;
            if (cost >= least || Mathf.Abs(hit.position.y - thing.y) > 1.8f)
                continue;
            least = cost;
            best = hit.position;
        }
        return best;
    }

    private float stares;

    private void UpdateFetching()
    {
        // One bite or one thing. Whoever is in the same room or stands in the way is bitten.
        if (TryDetectAnyPlayer(out PlayerHealth detected, out string reason) && !den.Barred(detected.transform.position) &&
            (den.Housed(detected.transform.position) == den.Housed(transform.position) || Vector3.Distance(detected.transform.position, transform.position) < 4f))
        {
            // In the very first night he stands and looks for a moment, so that a newcomer sees what comes at him.
            if (den.Learning && den.Housed(detected.transform.position) && (stares += Time.deltaTime) < 0.5f)
            {
                agent.isStopped = true;
                RotateTowardsPosition(detected.transform.position, 7f);
                return;
            }
            fetches = false;
            EnterChase(detected, reason);
            return;
        }
        if (stares > 0f)
        {
            stares = 0f;
            agent.isStopped = false;
        }
        if (agent.pathPending)
            return;
        if (routes.Blocked)
        {
            if (motion.sqrMagnitude >= 0.3f) // The end of a path that ends at the wall is not the thing behind it.
                return;
            lastKnownPlayerPos = errand; // The door in between is looked up from there.
            if (TryBreakIn())
                return;
            // Perhaps the way has only just opened and was looked for too early.
            float before = errandTimer;
            errandTimer += Time.deltaTime;
            if ((int)(before / 1.2f) != (int)(errandTimer / 1.2f))
                SetDestinationSafe(errandGoal = Before(errand));
            if (errandTimer > 5f)
            {
                fetches = false;
                EnterPatrol();
            }
            return;
        }
        errandTimer = 0f;
        if (Flat(errandGoal - transform.position) > 0.45f && !ReachedGoal(0.4f))
            return;
        if (den.Housed(transform.position) != den.Housed(errand) || Flat(errand - transform.position) > 3.2f)
            return;

        jawsFrom = errand;
        currentState = WerewolfState.Seizing;
        arrivedAtDestination = true;
        agent.isStopped = true;
        stateTimer = 1.5f;
        seized = false;
        SyncNetworkVariables();
    }

    private void UpdateSeizing()
    {
        RotateTowardsPosition(errand, 7f);
        stateTimer -= Time.deltaTime;
        if (!seized && stateTimer < 0.7f)
        {
            seized = true;
            jawsFrom = errand;
            if (den.Seized(this, errandWord))
                jaws = errandWord;
        }
        if (stateTimer > 0f)
            return;
        fetches = false;
        if (carries)
            GoCarrying();
        else
            EnterPatrol();
    }

    // --- away with it ---

    /// <summary>Away with what he holds. den.Carried when nobody sees him any more, den.Dropped when somebody makes him let go.</summary>
    internal bool CarryOff(Vector3 to)
    {
        if (!IsAuthoritative || isDead || beaten || resting || currentState is not (WerewolfState.Seizing or WerewolfState.Carrying))
            return false;
        awayTo = to;
        carries = true;
        if (currentState == WerewolfState.Carrying)
            GoCarrying();
        return true;
    }

    private void GoCarrying()
    {
        currentState = WerewolfState.Carrying;
        arrivedAtDestination = false;
        told = false;
        errandTimer = 0f;
        looksAgain = 1f;
        SyncNetworkVariables();
        agent.isStopped = false;
        pace = CarrySpeed * senses.speed;
        SetDestinationSafe(SampleNavMeshPoint(awayTo, 8f, awayTo));
    }

    private void UpdateCarrying()
    {
        looksAgain -= Time.deltaTime;
        if (looksAgain <= 0f)
        {
            looksAgain = 0.5f;
            if (Gone())
            {
                string word = InJaws;
                told = true;
                jaws = "";
                den.Carried(this, word);
                if (currentState == WerewolfState.Carrying)
                    EnterPatrol();
                return;
            }
        }
        if (agent.pathPending || !ReachedGoal(1.5f))
            return;
        // He is where he wanted to go, and somebody still sees him.
        PlayerHealth near = FindNearestAlivePlayer(transform.position);
        SetDestinationSafe(FindValidatedRetreatPoint(near != null ? near.transform.position : den.Home));
    }

    // Nobody can see it vanish out of his jaws.
    private bool Gone()
    {
        if (Flat(transform.position - den.Home) < 45f)
            return false;
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p.IsDead)
                continue;
            float far = Vector3.Distance(p.transform.position, transform.position);
            if (far < 35f || (far < 110f && HasLineOfSightToPlayer(p.transform)))
                return false;
        }
        return true;
    }

    // Whatever takes him off his errand, a spear, a flare, a trap, the wire, his death: what he held falls where he stands.
    private void LetGo()
    {
        if (squints && currentState is not (WerewolfState.Prowling or WerewolfState.Recoiling))
            squints = false;
        if (string.IsNullOrEmpty(jaws) || currentState is WerewolfState.Seizing or WerewolfState.Carrying)
            return;
        string word = jaws;
        jaws = "";
        if (den != null)
            den.Dropped(this, word, transform.position + transform.forward * 0.9f);
    }

    // The morning comes while he is on his way with it. Then he has got away.
    private void DawnTakes()
    {
        fetches = false;
        if (string.IsNullOrEmpty(jaws))
            return;
        string word = jaws;
        jaws = "";
        den.Carried(this, word);
    }

    // Another state is over. If he was only held up at a door, he goes on.
    private bool Onward()
    {
        if (!fetches || beaten || resting)
            return false;
        GoFetching();
        return true;
    }

    // --- between two errands ---

    /// <summary>He has nothing to do. Then somebody may tell him where people are.</summary>
    internal bool Idles => IsAuthoritative && den != null && !isDead && !beaten && !resting &&
        currentState is WerewolfState.Patrol or WerewolfState.Investigate or WerewolfState.Search;

    internal void Told(Vector3 at)
    {
        if (Idles)
            EnterInvestigate(at, "told");
    }

    /// <summary>The errand is over, he goes his own ways.</summary>
    internal void Release()
    {
        if (IsAuthoritative && !isDead && !beaten && !resting && Directed)
            EnterPatrol();
    }

    /// <summary>What he holds is written down somewhere else.</summary>
    internal void Forget() => jaws = "";

    /// <summary>Nobody sees him: he is somewhere else now.</summary>
    internal void Appear(Vector3 at)
    {
        if (!IsAuthoritative || isDead || beaten || resting || currentState == WerewolfState.Inactive)
            return;
        ShowBody(at);
        EnterPatrol();
    }

    // --- the bed ---

    /// <summary>From now on he sleeps there, or beside it where the ground is good. False: nothing fits, he keeps the den.</summary>
    internal bool Bed(Vector3 at)
    {
        if (!IsAuthoritative || den == null)
            return false;
        if (!denKnown)
        {
            denKnown = true;
            denHome = lairPosition;
        }
        bool fits = Lies(at, out Vector3 place);
        lairPosition = bed = fits ? place : denHome;
        // While he is away nobody sees him, and there he waits for the night.
        if (currentState == WerewolfState.Inactive)
            transform.position = lairPosition;
        return fits;
    }

    // Flat, under the open sky, away from walls and from the cabin, and he gets there on his own feet.
    private bool Lies(Vector3 at, out Vector3 place)
    {
        place = default;
        var way = new List<Vector3>();
        float turn = Mathf.Repeat(at.x * 7.3f + at.z * 3.1f, 360f);
        for (int i = 0; i < 60; i++)
        {
            Vector3 p = at + Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * (6f + i * 0.75f);
            p.y = at.y;
            if (!den.Settles(p, out Vector3 spot) || Flat(spot - den.Home) < 80f || den.Housed(spot))
                continue;
            if (NavMesh.FindClosestEdge(spot, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance < 1.6f)
                continue;
            if (Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.up, 14f, visionObstructionMask, QueryTriggerInteraction.Ignore))
                continue;
            bool flat = true;
            for (int k = 0; k < 8 && flat; k++)
            {
                Vector3 side = spot + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 1.5f;
                flat = WolfMotion.Under(side, out float ground) && Mathf.Abs(ground - spot.y + MeshLift) < 0.35f;
            }
            if (!flat || (routes != null && !routes.Plan(denHome, spot, way)))
                continue;
            place = spot;
            return true;
        }
        return false;
    }

    // --- the thing in his jaws, on every machine ---

    private Transform held3D, jawBone, noseBone;
    private string heldWord = "";
    private Vector3 heldMiddle, heldSize;
    private float heldSince;

    private void HoldInJaws()
    {
        string word = InJaws;
        if (word != heldWord)
        {
            heldWord = word;
            if (held3D != null)
                Destroy(held3D.gameObject);
            held3D = null;
            heldSince = Time.time;
            if (word != "")
                TakeUp(word);
        }
        if (held3D == null || jawBone == null)
            return;
        // Crosswise between the teeth, a little in front of them, upright as he carries his head.
        Vector3 ahead = jawBone.position - neck[2].position;
        Vector3 flat = new Vector3(ahead.x, 0f, ahead.z);
        Quaternion turn = Quaternion.LookRotation(flat.sqrMagnitude > 0.0001f ? flat : transform.forward, Vector3.up);
        float deep = Mathf.Min(heldSize.x, heldSize.z) * 0.5f;
        Vector3 teeth = jawBone.position + ahead.normalized * 0.12f;
        // He has it by the upper edge.
        // By one end of it: so it sticks out past his shoulder and is seen from behind, too.
        held3D.SetPositionAndRotation(teeth + turn * new Vector3(Mathf.Max(heldSize.x, heldSize.z) * 0.36f, -heldSize.y * 0.36f, deep * 0.8f), turn * heldTurn);
        held3D.position -= held3D.rotation * heldMiddle;
        // He snatches it up. It does not appear between his teeth.
        float up = Mathf.SmoothStep(0f, 1f, (Time.time - heldSince) / 0.35f);
        if (up < 1f && (jawsFrom - held3D.position).sqrMagnitude < 9f)
            held3D.position = Vector3.Lerp(jawsFrom, held3D.position, up);
    }

    private Quaternion heldTurn = Quaternion.identity;

    private void TakeUp(string word)
    {
        int cut = word.IndexOf('|');
        GameObject prefab = DebtHunt.World.CampaignState.Active != null ? DebtHunt.World.CampaignState.Active.Model(cut < 0 ? word : word.Substring(0, cut)) : null;
        if (prefab == null)
            return;
        Transform look = prefab.transform.Find("Visual");
        if (look == null)
            look = prefab.transform;
        held3D = new GameObject("In his jaws").transform;
        held3D.SetParent(transform.parent, false);
        Bounds all = default;
        bool any = false;
        foreach (MeshRenderer r in look.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!r.enabled || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null || r.name.Contains("_LOD1") || r.name.Contains("_LOD2") || r.name.Contains("_LOD3"))
                continue;
            Transform part = new GameObject(r.name).transform;
            Matrix4x4 m = look.worldToLocalMatrix * r.transform.localToWorldMatrix;
            part.SetParent(held3D, false);
            part.localPosition = Vector3.Scale(m.GetPosition(), look.lossyScale);
            part.localRotation = m.rotation;
            part.localScale = Vector3.Scale(m.lossyScale, look.lossyScale);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            Bounds b = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1));
                corner = part.localPosition + part.localRotation * Vector3.Scale(part.localScale, corner);
                if (any) all.Encapsulate(corner);
                else { all = new Bounds(corner, Vector3.zero); any = true; }
            }
        }
        heldMiddle = all.center;
        heldSize = all.size;
        // The long side goes across his muzzle.
        heldTurn = heldSize.x >= heldSize.z ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
        if (jawBone != null)
            return;
        foreach (Transform t in visualRoot.GetComponentsInChildren<Transform>(true))
            if (t.name == "Jaw") jawBone = t;
    }
}
