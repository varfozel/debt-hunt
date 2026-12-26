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
        float next,back=-99;
        Vector3 put;
        bool warned;

        internal CampaignBounds(WorldGrid world) => grid=world;

        internal void Update(PlayerController me)
        {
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
                Vector3 Ground(Vector3 p) => new(p.x,tile.surface.SampleHeight(p)+tile.transform.position.y,p.z);
                var above=Ground(at);
                // Something stands where he comes up, and it pushes him down again: then beside it.
                for(int k=0;k<32 && !Free(above);k++)
                    above=Ground(at+Quaternion.Euler(0,k*45+k/8*20,0)*Vector3.forward*(.7f+k/8*.7f));
                if(known==0 || Free(above)) to=above;
            }
            Debug.LogWarning($"Off the ground at {at:0.0}, back to {to:0.0}");
            me.transform.position=put=to+Vector3.up*.05f;
            body.enabled=true;
            me.SetMovementEnabled(true);
        }
    }
}
