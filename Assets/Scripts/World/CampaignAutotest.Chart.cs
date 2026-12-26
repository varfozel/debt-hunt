using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace DebtHunt.World
{
    // The bare bones of many forests in one file: where the places stand and how the roads run. tools/model plays its campaigns on it. Nobody plays here.
    internal sealed partial class CampaignAutotest
    {
        static readonly int[] charted={8651,24489,111,777,103,888,4242,5,64,1234,101,102,104,105,106,107,108,109,110,112};

        IEnumerable<Step> Chart()
        {
            Quick();
            foreach(int code in Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : charted)
            {
                yield return Chapter("chart "+code);
                yield return Must($"{code}: start",900,Enter(code));
                yield return Do($"{code}: write it down",60,Charted(code));
                yield return Do($"{code}: leave",120,LeaveIfInside());
            }
        }

        IEnumerator Charted(int code)
        {
            yield return Wait(.5f);
            var b=new StringBuilder();
            var c=CultureInfo.InvariantCulture;
            string N(float v) => v.ToString("0.0",c);
            var grid=State.Grid;
            b.Append($"forest {code} {State.World}\n");
            foreach(var l in grid.locations) if(l) b.Append($"site {l.kind} {N(l.transform.position.x)} {N(l.transform.position.z)} {N(l.radius)}\n");
            foreach(var r in grid.routes)
                b.Append($"route {r.from} {r.to} {N(r.width)} {string.Join(" ",r.points.Select(p=>N(p.x)+" "+N(p.z)))}\n");
            foreach(var s in grid.Spots) b.Append($"spot {s.kind} {N(s.at.x)} {N(s.at.z)}\n");
            b.Append($"lair {N(Hunt.Lair.x)} {N(Hunt.Lair.z)}\nend\n");
            File.AppendAllText(Path.Combine(folder,"chart.txt"),b.ToString());
            Check($"{code}: charted",grid.routes.Length>0 && grid.Spots.Length>0,$"{grid.routes.Length} roads, {grid.Spots.Length} small places");
        }
    }
}
