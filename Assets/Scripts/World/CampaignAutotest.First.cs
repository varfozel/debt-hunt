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
            yield return Do("lamp and inspection",60,FirstLamp());
            yield return Do("out of the gate and back",240,Stroll());
            yield return Must("dusk",60,Evening());
            yield return Do("the wolf",300,FirstMeeting());
            yield return Must("dawn",300,Daybreak());
            yield return Must("saved, left and loaded",600,Again("the second morning"));
            yield return Must("back to the menu",120,LeaveIfInside());
        }

        IEnumerator FirstLamp()
        {
            var lamp=Device(State.Home.Socket("firstLamp"));
            Need("the lamp is offered",lamp && lamp.gameObject.activeInHierarchy);
            Check("both options visible",Ask(lamp).Contains("Shift") && Ask(lamp).Contains("$25"));
            int money=Bank.CurrentMoney;
            Use(lamp.id);
            State.Use(lamp.id,Me.gameObject);
            yield return Frames(3);
            Same("one lamp, one sale",Bank.CurrentMoney,money+State.Price("Loot_Lamp",0));
            Check("offer gone",!lamp.gameObject.activeSelf);
            var pump=State.TestPrefabs["Loot_Pump"];
            string card=State.Inspect(pump);
            Check("pump inspection",card.Contains("$20") && card.Contains("$130") && card.Contains("1 part"),card);
            Check("inspection leaves it broken",pump.mended==0);
            bool simulateInput=CampaignKeys.Listened;
            if(simulateInput)
            {
                CampaignKeys.On=true;
                try
                {
                    CampaignKeys.Hold(KeyCode.Mouse1);
                    Same("holding RMB shows the inspection",pump.GetInteractionPrompt(),card);
                    CampaignKeys.Hold(KeyCode.Mouse1,false);
                    Check("release restores the prompt",pump.GetInteractionPrompt().Contains("[RMB]"));
                }
                finally { CampaignKeys.Rest(); CampaignKeys.On=false; }
            }
            yield return Again("the gate sale");
            Same("sale survives reload",Bank.CurrentMoney,money+State.Price("Loot_Lamp",0));
            Check("no second offer",State.On("first/lamp") && !Device(State.Home.Socket("firstLamp")).gameObject.activeSelf);
        }

        // He finds somebody with a lamp, he comes for a turned back, and he loses whoever shuts the door behind him.
        IEnumerator FirstMeeting()
        {
            Need("first night has its own cargo",State.TestItems.TryGetValue("first/tools",out var tools) && tools && tools.Prefab=="Loot_OldTools");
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
