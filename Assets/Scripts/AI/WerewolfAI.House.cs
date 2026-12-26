using UnityEngine;

// The cabin is five meters by six, and from his feet to his nose it is more than one. In there he goes slowly, along the axis of the doorway and
// not past its posts, and stays with his feet in the middle of the room: from there his claws reach every corner, and nothing of him the wall.
// All numbers in meters of the house: x to the right, z to the back.
public partial class WerewolfAI
{
    private const float Sill = -2.58f;                                                      // the doorway, 1.66 m wide, its middle at x = 0
    private const float RoomLeft = -0.45f, RoomRight = 1.25f, RoomFront = -1.25f, RoomBack = 0.75f; // where his feet may be
    private static readonly Vector3 Pipe = new Vector3(-1.78f, 0f, 1.45f);                  // of the stove. It has no collider.

    private Transform cabin;
    private float passes;   // which way he goes through the doorway: 1 in, -1 out
    private float passing;  // s, so long he keeps to its axis at most

    private bool Cabin()
    {
        if (cabin == null && DebtHunt.World.CampaignState.Active != null)
            cabin = DebtHunt.World.CampaignState.Active.Home.transform;
        return cabin != null;
    }

    private Vector3 ToHouse(Vector3 p) => cabin.InverseTransformPoint(p);
    private static bool InRoom(Vector3 p) => p.x > -3.1f && p.x < 3.1f && p.z > Sill && p.z < 2.6f && p.y > -1f && p.y < 3f;

    // Between the posts there is no room to rear up.
    private bool InDoorway
    {
        get
        {
            if (den == null || !Cabin())
                return false;
            Vector3 l = ToHouse(transform.position);
            return Mathf.Abs(l.x) < 1.5f && Mathf.Abs(l.z - Sill) < 1.3f;
        }
    }

    // m/s indoors
    private float HousePace => currentState switch
    {
        WerewolfState.Chase => 4.2f,
        WerewolfState.RetreatAfterHit or WerewolfState.GoingHome => 3.4f,
        WerewolfState.Carrying => 2.4f,
        _ => 2.1f
    };

    // A goal in the room is a place in its middle.
    private Vector3 Roomy(Vector3 goal)
    {
        if (den == null || !Cabin())
            return goal;
        Vector3 l = ToHouse(goal);
        if (!InRoom(l))
            return goal;
        l.x = Mathf.Clamp(l.x, RoomLeft + 0.05f, RoomRight - 0.05f);
        l.z = Mathf.Clamp(l.z, RoomFront + 0.05f, RoomBack - 0.05f);
        l.y = 0.1f;
        return cabin.TransformPoint(l);
    }

    // Through the doorway: first to a place before it, then straight through, and straight on until his hips are past the posts.
    private void House(Vector3 at, float dt, ref Vector3 aim, ref float want)
    {
        if (den == null || !Cabin() || (at - cabin.position).sqrMagnitude > 100f)
        {
            passes = 0f;
            return;
        }
        Vector3 l = ToHouse(at), g = ToHouse(agent.pathEndPosition);
        bool inside = InRoom(l), goalInside = InRoom(g);
        bool sill = Mathf.Abs(l.x) < 1.7f && l.z > -4.1f && l.z <= Sill;
        if (inside || sill)
            want = Mathf.Min(want, HousePace);
        else if (goalInside)
            want = Mathf.Min(want, Mathf.Sqrt(HousePace * HousePace + 12f * Mathf.Max(0f, Flat(new Vector3(l.x, 0f, l.z + 4f)))));

        Vector3 to = default;
        bool leads = false;
        if (inside != goalInside)
        {
            float dir = goalInside ? 1f : -1f, before = (Sill - l.z) * dir; // so far he still is before the doorway
            // Outside only on the porch. Around the house the path knows the way.
            if (inside || (before < 5f && Mathf.Abs(l.x) < 0.7f + before * 0.9f))
            {
                passes = dir;
                passing = 2.5f;
                leads = true;
                // Always on toward the axis, never back: whoever aims at a point beside him circles around it.
                bool wide = Mathf.Abs(l.x) > 0.26f;
                to = before > 2.4f ? new Vector3(0f, 0f, Sill - dir * 1.25f)
                    : new Vector3(0f, 0f, l.z + dir * (wide ? Mathf.Clamp(before - 0.95f, 0.05f, 1.1f) : 1.1f));
            }
        }
        else if (passes != 0f)
        {
            passing -= dt;
            float past = (l.z - Sill) * passes;
            if (past < 0f || past > (passes > 0f ? 1.3f : 1.4f) || passing <= 0f)
                passes = 0f;
            else
            {
                leads = true;
                to = new Vector3(l.x * 0.5f, 0f, l.z + passes * 1.1f);
            }
        }
        if (!leads)
            return;
        Vector3 way = cabin.TransformDirection(new Vector3(to.x - l.x, 0f, to.z - l.z));
        way.y = 0f;
        if (way.sqrMagnitude < 0.01f)
            return;
        aim = way;
        lineLeft = 0f;
        // First he turns, nearly on the spot, then he goes.
        if (inside || sill)
            want = Mathf.Min(want, Mathf.Lerp(HousePace, 0.35f, Mathf.InverseLerp(20f, 65f, Vector3.Angle(transform.forward, way))));
    }

    // In the room his feet do not come nearer to the walls and to the stove than he is long.
    private void Walls(Vector3 at)
    {
        if (den == null || !Cabin() || (at - cabin.position).sqrMagnitude > 30f)
            return;
        Vector3 l = ToHouse(at);
        if (!InRoom(l))
            return;
        Vector3 v = cabin.InverseTransformDirection(motion);
        bool through = Mathf.Abs(l.x) < 0.5f && passes < 0f;
        v.x = Mathf.Clamp(v.x, -May(l.x - RoomLeft), May(RoomRight - l.x));
        v.z = Mathf.Clamp(v.z, through ? -99f : -May(l.z - RoomFront), May(RoomBack - l.z));
        Vector3 off = new Vector3(l.x - Pipe.x, 0f, l.z - Pipe.z);
        float far = Flat(off);
        off /= Mathf.Max(0.1f, far);
        float closes = -Vector3.Dot(v, off), may = May(far - 1.45f);
        if (closes > may)
            v += off * (closes - may);
        v.y = 0f;
        motion = cabin.TransformDirection(v);
    }

    private static float May(float room) => Mathf.Sqrt(16f * Mathf.Max(0f, room));

    // For the body, on every machine: is he near walls, and where is the pipe?
    private void Surroundings()
    {
        limbs.Walls = Cabin() && (transform.position - cabin.position).sqrMagnitude < 81f;
        limbs.Housed = limbs.Lintel = false;
        if (!limbs.Walls)
            return;
        limbs.Post = cabin.TransformPoint(Pipe);
        Vector3 l = ToHouse(transform.position);
        limbs.Housed = InRoom(l);
        limbs.Lintel = Mathf.Abs(l.x) < 1.2f && Mathf.Abs(l.z - Sill) < 1.3f;
    }
}
