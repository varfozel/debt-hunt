using UnityEngine;

namespace DebtHunt.World
{
    // Where the hands of the player on this machine are, when it is no work of CampaignToil. See CampaignLabor.
    public sealed partial class CampaignState
    {
        internal bool Shoulders(out Vector3 spot)
        {
            spot=default;
            var me=PlayerHealth.LocalPlayer;
            if(!Leaning || !me || HomeDoor is not WorldDevice door || !door) return false;
            // The point of the leaf that is nearest to his chest.
            var chest=me.transform.position+Vector3.up*1.25f;
            spot=door.TryGetComponent<BoxCollider>(out var leaf) && leaf.enabled ? leaf.ClosestPoint(chest) : door.ClosedAt+Vector3.up*1.25f;
            return true;
        }

        // The same place in which TickPush counts him. Once his hands are on it they stay, also when the cart halts for a moment.
        internal bool Tailboard(bool already,out Vector3 spot)
        {
            spot=default;
            if(!pulled || players.Count<2 || !scenery || scenery.Cart is not Transform t || !t) return false;
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead || CartPuller==me.transform || !me.TryGetComponent<PlayerController>(out var legs) || legs.Carrying ||
                !Pushes(legs,t)) return false;
            var way=-Vector3.ProjectOnPlane(t.forward,Vector3.up).normalized;
            if(Vector3.Dot(Vector3.ProjectOnPlane(me.transform.forward,Vector3.up).normalized,way)<.7f) return false;
            if(!already && !Moving(legs)) return false;
            // The board is as high as his hips, he takes it where he stands.
            var at=t.InverseTransformPoint(me.transform.position);
            spot=t.TransformPoint(new Vector3(Mathf.Clamp(at.x,-.35f,.35f),0,TailAt));
            spot.y=me.transform.position.y+TailHigh;
            return at.z<TailAt+1.05f;
        }
        const float TailAt=1.26f,TailHigh=.9f; // of our cart: from its middle to the outside of the board behind, and up from the ground
    }
}
