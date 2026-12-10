using UnityEngine;

namespace Leidian.Battle
{
    // Distances are Unity world units along the forward axis; offsets are measured in the local rail frame.
    public static class RailCourse
    {
        public const float Speed = 52f;
        public const float BossDistance = 95f * Speed;
        public const int StructureMask = 1 << 8;

        public static Vector3 Centre(float s)
        {
            float t = s / Speed;
            float descent = Mathf.SmoothStep(0,1,Mathf.InverseLerp(21,34,t));
            float turn = Mathf.SmoothStep(0,1,Mathf.InverseLerp(85,98,t));
            return new Vector3(42f*Mathf.Sin(s*.0015f) + 210f*turn,
                11f*Mathf.Sin(s*.002f) - 35f*descent, s);
        }

        public static Quaternion Attitude(float s)
        {
            return Quaternion.LookRotation(Centre(s+1f)-Centre(s-1f),Vector3.up);
        }

        public static Vector3 Point(float s, float x, float y)
        {
            return Centre(s) + Attitude(s)*new Vector3(x,y,0);
        }
    }
}
