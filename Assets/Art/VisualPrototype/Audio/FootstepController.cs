using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.Sound
{
    public sealed class FootstepController : MonoBehaviour
    {
        public AudioManager manager;
        public AudioSource[] voices;
        public AudioReverbFilter[] roomEffects;
        public SurfaceAudioProfile grass,dirt,gravel,stone,wood;
        public Terrain terrain;
        public TerrainLayer grassLayer,trailLayer,mudLayer;
        public DebtHunt.Art.GroundCover cover;
        public Transform[] timberRoots,stoneRoots;
        readonly HashSet<Vector2Int> grit=new();
        readonly System.Random random=new();
        float[,,] weights;
        TerrainLayer[] layers;
        AudioClip previous;
        int voice;
        Vector3 lastPosition;
        float speed;
        bool tracking;
        float lastWet=-1;

        void Awake()
        {
            var data=terrain.terrainData;
            layers=data.terrainLayers;
            weights=data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight);
            // Patch 5 consists of instanced pebble clusters without individual colliders.
            foreach(var p in cover.patches[5].placements) grit.Add(Cell(p.x,p.y));
        }

        static Vector2Int Cell(float x,float z)=>new Vector2Int(Mathf.RoundToInt(x*1.6f),Mathf.RoundToInt(z*1.6f));
        void OnEnable()=>NoiseSystem.OnNoiseEmitted+=OnNoise;
        void OnDisable()=>NoiseSystem.OnNoiseEmitted-=OnNoise;

        void LateUpdate()
        {
            var pc=manager.player;
            if(!pc || !pc.isActiveAndEnabled) { tracking=false; return; }
            Vector3 current=pc.transform.position;
            Vector3 delta=current-lastPosition;
            delta.y=0;
            if(tracking && Time.deltaTime>0)
                speed=Mathf.Lerp(speed,Mathf.Min(8,delta.magnitude/Time.deltaTime),1-Mathf.Exp(-12*Time.deltaTime));
            tracking=true;
            lastPosition=current;
            float wet=manager.Indoors;
            if(Mathf.Abs(wet-lastWet)<.005f) return;
            lastWet=wet;
            foreach(var filter in roomEffects)
            {
                filter.enabled=wet>.01f;
                if(filter.enabled) filter.room=Mathf.Lerp(-6500,-1150,wet);
            }
        }

        static bool Under(Transform t,Transform[] roots)
        {
            foreach(var root in roots) if(root && t.IsChildOf(root)) return true;
            return false;
        }

        SurfaceAudioProfile Surface(Vector3 foot)
        {
            if(Physics.Raycast(foot+Vector3.up*.28f,Vector3.down,out var hit,1.35f,~0,QueryTriggerInteraction.Ignore))
            {
                if(Under(hit.collider.transform,stoneRoots)) return stone;
                if(Under(hit.collider.transform,timberRoots)) return wood;
                if(!(hit.collider is TerrainCollider)) return stone;
            }
            var local=foot-terrain.transform.position;
            var size=terrain.terrainData.size;
            int x=Mathf.Clamp((int)(local.x/size.x*weights.GetLength(1)),0,weights.GetLength(1)-1);
            int z=Mathf.Clamp((int)(local.z/size.z*weights.GetLength(0)),0,weights.GetLength(0)-1);
            float trail=0,meadow=0;
            for(int i=0;i<layers.Length;i++)
            {
                if(layers[i]==trailLayer || layers[i]==mudLayer) trail+=weights[z,x,i];
                if(layers[i]==grassLayer) meadow+=weights[z,x,i];
            }
            if(grit.Contains(Cell(foot.x,foot.z))) return gravel;
            return trail>.37f || meadow<.18f ? dirt : grass;
        }

        void OnNoise(Vector3 position,float radius,string tag)
        {
            var pc=manager.player;
            if(!pc || !pc.isActiveAndEnabled || !manager.listener || !manager.listener.isActiveAndEnabled ||
                (position-pc.transform.position).sqrMagnitude>.012f ||
                ((Mirror.NetworkClient.active || Mirror.NetworkServer.active) && !pc.isLocalPlayer)) return;
            // The original controller already schedules events at the correct stride intervals.
            float level=tag switch
            {
                "PlayerWalk"=>.62f, "PlayerCrouch"=>.32f, "PlayerSprint"=>.88f,
                "PlayerJump"=>.49f, "PlayerLand"=>1f, _=>0f
            };
            if(level==0) return;
            if(tag!="PlayerLand" && tag!="PlayerJump")
            {
                if(tracking && speed<.08f) return;
                level*=Mathf.Lerp(.72f,1.06f,speed/6);
            }
            var profile=Surface(position);
            var clip=profile.Pick(random,previous);
            if(!clip) return;
            previous=clip;
            var source=voices[voice];
            voice=(voice+1)%voices.Length;
            source.pitch=Mathf.Lerp(profile.pitch.x,profile.pitch.y,(float)random.NextDouble())*
                (tag=="PlayerLand" ? .88f : tag=="PlayerSprint" ? 1.04f : 1f);
            source.PlayOneShot(clip,profile.gain*level*(.86f+.14f*(float)random.NextDouble()));
        }
    }
}
