using System.Collections.Generic;
using DebtHunt.Sound;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.Art
{
    [DisallowMultipleComponent]
    public sealed class PrototypeSurvival : MonoBehaviour
    {
        public TextMeshProUGUI status;
        GameManager game;
        DayNightCycle clock;
        PlayerHealth health;
        WerewolfAI wolf;
        Light sun;
        AudioZone cabin;
        AmbienceController ambience;
        ParticleSystem rain;
        NavMeshData mesh;
        NavMeshDataInstance instance;
        Vector3 start;
        Quaternion facing;
        int seed;
        float storm, mist, nextStatus;
        bool finished;

        public void Setup(PrototypeLocalSession session, GameManager manager, Transform room)
        {
            game = manager;
            clock = manager.DayNightCycle;
            if (!clock) { enabled = false; return; }
            sun = transform.Find("Lighting/Warm_Sun").GetComponent<Light>();
            health = session.player.GetComponent<PlayerHealth>();
            start = health.transform.position;
            facing = health.transform.rotation;
            cabin = room.GetComponent<AudioZone>();
            ambience = GetComponentInChildren<AmbienceController>();
            seed = game.TryGetComponent<PrototypeTrade>(out var trade) ? trade.weatherSeed : session.weatherSeed;
            clock.OnDayStarted += Dawn;
            CreateRain(session.rainMaterial);
            if (!NetworkClient.active || NetworkServer.active) BuildHuntingGround(session, room);
        }

        void Dawn(int day)
        {
            if (NetworkClient.active)
            {
                if (!NetworkServer.active || game.IsDebtPaid) return;
                int slot = 0;
                foreach (var teammate in PlayerHealth.AllPlayers)
                {
                    if (!teammate || !teammate.IsDead) continue;
                    DebtHuntNetworkManager.DebtSingleton.GetSpawnTransform(slot++,out var p,out var rot);
                    game.NotifyPlayerRevivedInField(teammate);
                    teammate.Respawn(p,rot);
                }
                return;
            }
            if (health.IsDead && !game.IsDebtPaid)
            {
                game.NotifyPlayerRevivedInField(health);
                health.Respawn(start, facing);
            }
        }

        internal static List<NavMeshBuildSource> CollectObstacles(Bounds bounds)
        {
            var sources = new List<NavMeshBuildSource>();
            Physics.SyncTransforms();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && (c.isTrigger || c.GetComponentInParent<PlayerController>()));
            // Player builds cannot read vertex buffers from GPU-only meshes. Keep those
            // obstacles in the bake without changing the imported mesh or physics collider.
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                if (source.shape != NavMeshBuildSourceShape.Mesh ||
                    source.sourceObject is not Mesh geometry || geometry.isReadable) continue;

                var local = geometry.bounds;
                var matrix = source.transform;
                var extent = Vector3.Scale(local.size, matrix.lossyScale);
                sources[i] = new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    area = 1, // Not Walkable, including the flat top of the proxy
                    transform = Matrix4x4.TRS(matrix.MultiplyPoint3x4(local.center), matrix.rotation, Vector3.one),
                    size = Vector3.Max(Vector3.one * .01f, new Vector3(
                        Mathf.Abs(extent.x), Mathf.Abs(extent.y), Mathf.Abs(extent.z)))
                };
            }
            return sources;
        }

        // Collect before spawning loot. Neither pickups nor the FPS capsule should carve the road.
        void BuildHuntingGround(PrototypeLocalSession session, Transform room)
        {
            var terrain = session.terrain;
            var size = terrain.terrainData.size;
            var bounds = new Bounds(terrain.transform.position + size*.5f, size + Vector3.up*30);
            var sources = CollectObstacles(bounds);
            // Leave the wolf's entire melee reach outside the cabin, even through thin walls.
            sources.Add(new NavMeshBuildSource {
                shape = NavMeshBuildSourceShape.Box, area = 1,
                transform = Matrix4x4.TRS(room.position, room.rotation, Vector3.one),
                size = Vector3.Scale(cabin.size, room.lossyScale) + new Vector3(5,12,5)
            });
            var agent = session.predator.GetComponent<NavMeshAgent>();
            mesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(agent.agentTypeID), sources,
                bounds, Vector3.zero, Quaternion.identity);
            if (mesh) instance = NavMesh.AddNavMeshData(mesh);
            var route = new List<Transform>();
            var path = new NavMeshPath();
            foreach (var pickup in session.pickups)
            {
                var point = new Vector3(pickup.point.x,0,pickup.point.y) * (size.x/100);
                point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
                if (!instance.valid || !NavMesh.SamplePosition(point,out var hit,4,NavMesh.AllAreas)) continue;
                if (route.Count > 0 && (!NavMesh.CalculatePath(route[0].position,hit.position,NavMesh.AllAreas,path)
                    || path.status != NavMeshPathStatus.PathComplete)) continue;
                var mark = new GameObject("Patrol " + route.Count).transform;
                mark.SetParent(transform,false);
                mark.position = hit.position;
                route.Add(mark);
            }
            if (route.Count < 2)
            {
                Debug.LogError("No connected hunt route. Check terrain collision and navigation settings.",this);
                return;
            }
            var lair = route[route.Count-1].position;
            wolf = Instantiate(session.predator,lair,Quaternion.identity);
            wolf.ConfigurePatrol(lair,route.ToArray());
            if (NetworkServer.active) NetworkServer.Spawn(wolf.gameObject);
        }

        void CreateRain(Material material)
        {
            var emitter = new GameObject("Local rainfall");
            emitter.transform.SetParent(transform,false);
            emitter.transform.rotation = Quaternion.LookRotation(new Vector3(.12f,-1,.04f),Vector3.forward);
            rain = emitter.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 13;
            main.startLifetime = .68f;
            main.startSize = .027f;
            main.startColor = new Color(.76f,.87f,1,.58f);
            main.maxParticles = 950;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16,16,.15f);
            var emission = rain.emission;
            emission.rateOverTime = 0;
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .027f;
            renderer.lengthScale = 1;
            rain.Play();
        }

        void LateUpdate()
        {
            if (finished) return;
            if (!game || !health || !clock) return;
            if (!wolf) wolf = WerewolfAI.ActiveInstance;
            if (game.IsDebtPaid || clock.IsCycleFinished || game.CurrentRunState == GameManager.RunState.Defeated)
            {
                finished = true;
                clock.SetPaused(true);
                clock.enabled = false;
                rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (ambience) ambience.storm = 0;
                if (wolf) wolf.gameObject.SetActive(false);
                if (!game.IsDebtPaid) health.GetComponent<PlayerInteraction>().SetInteractionEnabled(false);
                if (status) status.text = game.IsDebtPaid ? "Борг сплачено   /   Полювання завершено" :
                    "Поразка   /   Шоста ніч минула, борг залишився";
                return;
            }
            if (clock.IsPaused) return;

            // Four fronts per phase. Each day contains both a shower and a bank of fog.
            int front = (seed + clock.CurrentDay * 3 + (clock.IsNight ? 2 : 0)
                + Mathf.Min(3, (int)(clock.PhaseProgress*4))) & 3;
            storm = Mathf.MoveTowards(storm, front == 0 ? 1 : 0, Time.deltaTime*.22f);
            mist = Mathf.MoveTowards(mist, front == 1 ? 1 : 0, Time.deltaTime*.16f);
            // DayNightCycle supplies the unmodified base each Update.
            RenderSettings.fogDensity += .024f*mist + .009f*storm;
            sun.intensity *= 1 - .38f*storm - .15f*mist;
            if (ambience) ambience.storm = storm;
            var p = health.transform.position;
            bool inside = cabin.Weight(p + Vector3.up) > .5f;
            rain.transform.position = p + new Vector3(-.7f,7,0);
            var emission = rain.emission;
            emission.rateOverTime = inside ? 0 : storm*1250;
            if (inside && rain.particleCount > 0) rain.Clear();

            if (!status || Time.time < nextStatus) return;
            nextStatus = Time.time + .2f;
            string phase = clock.IsNight ? "Ніч" : clock.PhaseProgress >= .8f ? "Сутінки" : "День";
            string weather = storm > .3f ? "Дощ" : mist > .3f ? "Туман" : "Без опадів";
            string danger = health.IsDead ? (clock.CurrentDay == clock.TotalDays && clock.IsNight
                ? "Загибель · Остання ніч" : "Загибель · Повернення на світанку") :
                inside ? "Укриття" : wolf && wolf.IsChasingPlayer ? "Вовкулака переслідує!" :
                clock.IsNight && wolf ? "Вовкулака на полюванні" : "Ліс";
            if (!health.IsDead) danger += $"   /   Здоров’я {health.CurrentHearts}/{health.MaxHearts}";
            status.text = $"{phase} {clock.CurrentDay}/{clock.TotalDays}    {clock.GetFormattedTimeRemaining()}     /     {weather}     /     {danger}";
            status.color = health.IsDead || (!inside && wolf && wolf.IsChasingPlayer)
                ? new Color(1,.47f,.32f) : new Color(.75f,.91f,.92f);
        }

        void OnDestroy()
        {
            if (clock) clock.OnDayStarted -= Dawn;
            if (instance.valid) instance.Remove();
            if (mesh) Destroy(mesh);
        }
    }
}
