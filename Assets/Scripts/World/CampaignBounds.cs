using UnityEngine;

namespace DebtHunt.World
{
    // Keeps the player of this machine on the ground and on the map. The bank at the edge stops him first,
    // this is for whoever gets past it or through a gap in the ground: there is nothing below that would end the fall.
    internal sealed class CampaignBounds
    {
        const float Warn=25,Under=1.2f;
        readonly WorldGrid grid;
        // Where he last stood well, the newest at the end.
        readonly Vector3[] firm=new Vector3[6];
        int known;
        static readonly RaycastHit[] rays=new RaycastHit[24];
        float next,back=-99,since;
        Vector3 put;
        bool warned,held;

        internal CampaignBounds(WorldGrid world) => grid=world;

        static Vector3 Ground(WorldChunk tile,Vector3 p) => new(p.x,tile.surface.SampleHeight(p)+tile.transform.position.y,p.z);

        // Now and then the physics does not find new ground for a few frames: rays go through it, and so does a body.
        internal bool Firm(Vector3 at)
        {
            var tile=grid.At(at);
            var floor=tile && tile.surface ? tile.surface.GetComponent<TerrainCollider>() : null;
            if(!floor) return true;
            int n=Physics.RaycastNonAlloc(Ground(tile,at)+Vector3.up*6,Vector3.down,rays,12,~0,QueryTriggerInteraction.Ignore);
            while(n-->0) if(rays[n].collider==floor) return true;
            return false;
        }

        // True as long as he hangs over ground that is not there yet. He notices nothing, it is a matter of frames.
        internal bool Hold(PlayerController me)
        {
            var at=me.transform.position;
            if(held)
            {
                if(Time.realtimeSinceStartup-since<8 && !Firm(at)) return true;
                held=false;
                if(!me.TryGetComponent(out PlayerHealth health) || !health.IsDead) me.SetMovementEnabled(true);
                return false;
            }
            var tile=me.IsMovementEnabled ? grid.At(at) : null;
            if(!tile || !tile.surface || !me.TryGetComponent(out CharacterController body)) return false;
            float foot=body.center.y-body.height*.5f;
            var ground=Ground(tile,at);
            if(at.y+foot>ground.y-.1f || Firm(at)) return false;
            Debug.LogWarning($"The ground is missing at {at:0.0}, he waits for it");
            me.SetMovementEnabled(false);
            body.enabled=false;
            me.transform.position=ground+Vector3.up*(.05f-foot);
            body.enabled=true;
            held=true;
            since=Time.realtimeSinceStartup;
            return true;
        }

        internal void Update(PlayerController me)
        {
            if(Hold(me)) return;
            var at=me.transform.position;
            float edge=grid.size*.5f-Mathf.Max(Mathf.Abs(at.x),Mathf.Abs(at.z));
            if(edge<Warn && !warned)
            {
                warned=true;
                CampaignHud.Say("Nothing out there but forest. Turn back.",5);
            }
            else if(edge>Warn+9) warned=false;

            var tile=edge>.5f ? grid.At(at) : null;
            if(tile && at.y>tile.surface.SampleHeight(at)+tile.transform.position.y-Under)
            {
                if(Time.time<next || edge<Warn-4 || !me.IsGrounded || me.IsVaulting) return;
                next=Time.time+.5f;
                if(known>0 && (firm[known-1]-at).sqrMagnitude<9) return;
                if(known==firm.Length) System.Array.Copy(firm,1,firm,0,--known);
                firm[known++]=at;
                return;
            }
            // The dead stay where they are, they get a new place in the morning.
            if(!me.IsMovementEnabled || known==0 && !tile || Time.time-back<.3f) return;
            // He falls again where he has just been put: the ground gives way there, too. Then to the place before it.
            bool again=Time.time-back<5 && (put-at).sqrMagnitude<144;
            if(again && known>1) known--;
            back=Time.time;
            me.SetMovementEnabled(false);
            var body=me.GetComponent<CharacterController>();
            body.enabled=false; // Or he would stand in his own way.
            // The last firm place may be far off, after a night in another house for instance. Then to the ground above his head.
            Vector3 to=known>0 ? firm[known-1] : at;
            if(tile && (known==0 || !again && (to-at).sqrMagnitude>900))
            {
                float r=body.radius;
                bool Free(Vector3 foot) => !Physics.CheckCapsule(foot+Vector3.up*(r+.1f),foot+Vector3.up*(body.height-r),r*.95f,~0,QueryTriggerInteraction.Ignore);
                var above=Ground(tile,at);
                // Something stands where he comes up, and it pushes him down again: then beside it.
                for(int k=0;k<32 && !Free(above);k++)
                    above=Ground(tile,at+Quaternion.Euler(0,k*45+k/8*20,0)*Vector3.forward*(.7f+k/8*.7f));
                if(known==0 || Free(above)) to=above;
            }
            Debug.LogWarning($"Off the ground at {at:0.0}, back to {to:0.0}");
            me.transform.position=put=to+Vector3.up*.05f;
            body.enabled=true;
            me.SetMovementEnabled(true);
        }
    }
}
