using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Is this build alive at all? Everything once and nothing thoroughly, in a few minutes: the first part of the big check.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> First()
        {
            Quick();
            yield return Must("menu",60,MenuIsThere());
            yield return Must("a new world",900,Enter(report.seed));
            yield return Must("he stands in the yard",60,InTheYard());
            yield return Do("sold something, bought something",120,Trade());
            yield return Do("out of the gate and back",240,Stroll());
            yield return Must("dusk",60,Evening());
            yield return Do("the wolf",300,FirstMeeting());
            yield return Must("dawn",300,Daybreak());
            yield return Must("saved, left and loaded",600,Again("the second morning"));
            yield return Must("back to the menu",120,LeaveIfInside());
        }

        // He finds somebody with a lamp, he comes for a turned back, and he loses whoever shuts the door behind him.
        IEnumerator FirstMeeting()
        {
            var wolf=Wolf;
            Need("he is out",wolf);
            guarded=true;
            yield return Clearing(12);
            Need("he stands on the road",Bring(wolf,there));
            for(float t=0;t<5 && !Notices(wolf);t+=Time.deltaTime) { Aim(wolf); Lamp(true); yield return null; }
            Need("he notices a lamp in his face",Notices(wolf),How(wolf));
            for(float t=0;t<8 && !Comes(wolf);t+=Time.deltaTime)
            {
                Look(Feet+Vector3.ProjectOnPlane(Feet-wolf.transform.position,Vector3.up)+Vector3.up*1.6f);
                yield return null;
            }
            Check("he comes for a turned back",Comes(wolf),How(wolf));
            yield return Peace(wolf);
        }
    }
}
