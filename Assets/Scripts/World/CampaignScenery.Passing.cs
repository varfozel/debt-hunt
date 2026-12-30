using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // From the arms to the bench or the cart and back. The rules count at once, the picture follows the hands: what has just been laid down is
    // hidden until the hands have brought theirs there, and what has just been taken stays until they have hold of it. So it is always one.
    public sealed partial class CampaignScenery
    {
        internal sealed class Passing
        {
            internal Transform body;
            internal string name;
            internal Quaternion rest;   // how it stands in its prefab
            internal float until;
            internal bool gone,claimed; // gone: taken away already, only its picture is still there
        }
        readonly List<Passing> passing=new();
        const float Hidden=.45f,Stays=.45f,Near=3.6f;

        static void Draw(Transform body,bool on)
        {
            if(!body) return;
            foreach(var r in body.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff=!on;
        }

        void Comes(Transform body,string name)
        {
            if(!body) return;
            Draw(body,false);
            passing.Add(new Passing{body=body,name=name,rest=Rest(name),until=Time.time+Hidden});
        }

        void Goes(Transform body,string name)
        {
            if(!body) return;
            bool seen=true;
            for(int i=passing.Count-1;i>=0;i--)
                if(passing[i].body==body) { seen=false; passing.RemoveAt(i); }
            if(!seen) { body.gameObject.SetActive(false); Destroy(body.gameObject); return; }
            passing.Add(new Passing{body=body,name=name,rest=Rest(name),until=Time.time+Stays,gone=true});
        }

        Quaternion Rest(string name)
        {
            var look=state.Look(name);
            return look ? look.transform.localRotation : Quaternion.identity;
        }

        // Nobody waits for the last hand any more: what goes is gone, what comes is there.
        void Settle_() { foreach(var p in passing) p.until=0; MovePassing(); }

        void MovePassing()
        {
            for(int i=passing.Count-1;i>=0;i--)
            {
                var p=passing[i];
                if(p.body && Time.time<p.until) continue;
                passing.RemoveAt(i);
                End(p);
            }
        }

        static void End(Passing p)
        {
            if(!p.body) return;
            if(!p.gone) { Draw(p.body,true); return; }
            p.body.gameObject.SetActive(false);
            Destroy(p.body.gameObject);
        }

        // The words may be newer than the picture.
        void Catch()
        {
            ShowCargo();
            ShowStrap();
            string word=state.Word(CampaignState.OnBench);
            if(!ReferenceEquals(word,pieceWord)) Lie(word);
        }

        Passing Closest(string name,Vector3 feet,bool gone)
        {
            Catch();
            Passing best=null;
            float least=Near*Near;
            foreach(var p in passing)
            {
                if(p.gone!=gone || p.claimed || p.name!=name || !p.body) continue;
                float far=(p.body.position-feet).sqrMagnitude;
                if(far>=least) continue;
                least=far;
                best=p;
            }
            return best;
        }

        // He has hold of it: from now on it is the one in his arms, and it begins just where this one stood.
        internal bool Take(string name,Vector3 feet,in HeldPose pose,out Vector3 middle,out Quaternion way)
        {
            middle=feet;
            way=Quaternion.identity;
            var p=Closest(name,feet,true);
            if(p==null) return false;
            Where(p,pose,out middle,out way);
            passing.Remove(p);
            End(p);
            return true;
        }

        // The one that waits for what he lays down.
        internal Passing Claim(string name,Vector3 feet)
        {
            var p=Closest(name,feet,false);
            if(p==null) return null;
            p.claimed=true;
            p.until=Time.time+1;
            return p;
        }

        // It has arrived.
        internal void Arrive(Passing p)
        {
            if(p!=null && passing.Remove(p)) End(p);
        }

        internal bool Where(Passing p,in HeldPose pose,out Vector3 middle,out Quaternion way)
        {
            middle=default;
            way=Quaternion.identity;
            if(p==null || !p.body) return false;
            middle=p.body.TransformPoint(LocalBounds(p.body).center);
            way=p.body.rotation*Quaternion.Inverse(p.rest)*Quaternion.Inverse(pose.turn);
            return true;
        }

        // For the tests: how many of these are drawn on the bench and on the cart.
        internal int Drawn(string name)
        {
            int n=0;
            bool Seen(Transform t)
            {
                if(!t || !t.gameObject.activeInHierarchy) return false;
                foreach(var r in t.GetComponentsInChildren<Renderer>()) if(r.enabled && !r.forceRenderingOff) return true;
                return false;
            }
            if(pieceName==name && Seen(piece)) n++;
            for(int i=0;i<cargo.Count;i++) if(cargo[i] && cargoNames[i]==name && Seen(cargo[i].transform)) n++;
            foreach(var p in passing) if(p.gone && p.name==name && Seen(p.body)) n++;
            return n;
        }
    }
}
