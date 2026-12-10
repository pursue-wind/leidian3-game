using System;

namespace Leidian.Effects
{
    public enum DungeonId
    {
        LightningStorm = 1001, // Lv.20 -> 静电力场 5024
        AsteroidBelt = 1002,   // Lv.40 -> 引力弹弓 5022
        GiantHive = 1003,      // Lv.60 -> 蜂巢思维 5011
        DeathStar = 1004,      // Lv.80 -> 蓄力重击 5025
        BlackHole = 1005       // Lv.100 -> 时空回溯 5026
    }

    public struct Vec2
    {
        public float X;
        public float Y;
        public Vec2(float x, float y) { X = x; Y = y; }
    }

    public struct DungeonTickOutput
    {
        public bool SpawnLightningStrike;
        public bool SpawnDestructibleAsteroid;
        public bool SpawnHiveWave;
        public bool SweepSuperLaserActive;
        public Vec2 GravityPullVelocity; // Non-zero in BlackHole dungeon
    }

    /// <summary>
    /// Deterministic environment mechanics & exclusive power drop mapping for all 5 extra dungeons (F8.2).
    /// </summary>
    public sealed class DungeonMechanicRuntime
    {
        public DungeonId Dungeon { get; private set; }
        private float _timer;
        private float _cycleDuration;

        public DungeonMechanicRuntime(DungeonId id)
        {
            Dungeon = id;
            _cycleDuration = GetCycleSec(id);
        }

        public static int GetExclusivePowerId(DungeonId id)
        {
            switch (id)
            {
                case DungeonId.LightningStorm: return 5024;
                case DungeonId.AsteroidBelt: return 5022;
                case DungeonId.GiantHive: return 5011;
                case DungeonId.DeathStar: return 5025;
                case DungeonId.BlackHole: return 5026;
                default: return 0;
            }
        }

        public static int GetUnlockLevel(DungeonId id)
        {
            switch (id)
            {
                case DungeonId.LightningStorm: return 20;
                case DungeonId.AsteroidBelt: return 40;
                case DungeonId.GiantHive: return 60;
                case DungeonId.DeathStar: return 80;
                case DungeonId.BlackHole: return 100;
                default: return 1;
            }
        }

        public DungeonTickOutput Tick(float dt, Vec2 fighterPos)
        {
            DungeonTickOutput outp = default(DungeonTickOutput);
            _timer += dt;

            switch (Dungeon)
            {
                case DungeonId.LightningStorm:
                    if (_timer >= _cycleDuration)
                    {
                        _timer -= _cycleDuration;
                        outp.SpawnLightningStrike = true;
                    }
                    break;

                case DungeonId.AsteroidBelt:
                    if (_timer >= _cycleDuration)
                    {
                        _timer -= _cycleDuration;
                        outp.SpawnDestructibleAsteroid = true;
                    }
                    break;

                case DungeonId.GiantHive:
                    if (_timer >= _cycleDuration)
                    {
                        _timer -= _cycleDuration;
                        outp.SpawnHiveWave = true;
                    }
                    break;

                case DungeonId.DeathStar:
                    // 4s warning, 2s sweeping laser active per 6s cycle
                    float phase = _timer % _cycleDuration;
                    outp.SweepSuperLaserActive = phase >= 4.0f;
                    break;

                case DungeonId.BlackHole:
                    // Singularity at top-center (0, 6.0) pulls fighter proportionally stronger when closer
                    float dx = 0f - fighterPos.X;
                    float dy = 6.0f - fighterPos.Y;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 0.1f)
                    {
                        float strength = Math.Min(3.5f, 12.0f / (dist + 2.0f));
                        outp.GravityPullVelocity = new Vec2((dx / dist) * strength, (dy / dist) * strength);
                    }
                    break;
            }
            return outp;
        }

        private static float GetCycleSec(DungeonId id)
        {
            switch (id)
            {
                case DungeonId.LightningStorm: return 3.5f;
                case DungeonId.AsteroidBelt: return 2.5f;
                case DungeonId.GiantHive: return 5.0f;
                case DungeonId.DeathStar: return 6.0f;
                default: return 1.0f;
            }
        }
    }
}
