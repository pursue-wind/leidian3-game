#if UNITY_EDITOR
using System.Collections.Generic;
using Leidian.Battle;
using UnityEditor;
using UnityEngine;

namespace Leidian.Editor
{
    internal static partial class RailSceneBuilder
    {
        internal static void AddReferenceFlightArt(RailMission mission)
        {
            var fighter = mission.airframe.GetComponent<MeshRenderer>();
            var paint = fighter.sharedMaterials;
            paint[RailAircraftMesh.Blue] = Paint("Scarlet tips","Leidian/Flight Metal",new Color(.88f,.065f,.08f),null,.46f);
            fighter.sharedMaterials = paint;
            var flame = Paint("Twin reheat","Leidian/Jet Plume",new Color(.39f,.52f,1f));
            flame.SetFloat("_Reheat",1f);
            foreach (var jet in mission.jetPlumes)
                jet.GetComponent<Renderer>().sharedMaterial = flame;

            var rounds = mission.weapons;
            var casing = rounds.missileTemplate.GetComponentInChildren<MeshFilter>(true);
            casing.sharedMesh = RailAircraftMesh.BuildArcadeRocket(Dir+"Lock rocket.asset");
            casing.transform.localScale = Vector3.one;
            casing.GetComponent<Renderer>().sharedMaterials = paint;
            foreach (var item in new[] { rounds.missileTemplate, rounds.threatTemplate })
            {
                // A narrow incandescent ribbon sits inside the slower expanding opaque smoke.
                var trail = item.GetComponent<TrailRenderer>();
                trail.time = .13f;
                trail.startWidth = .30f;
                trail.endWidth = .02f;
            }
            var tracer = rounds.gunTemplate.GetComponentInChildren<MeshRenderer>(true);
            tracer.sharedMaterial = Paint("Cannon tracer gold","Leidian/Flight Metal",new Color(1f,.76f,.31f),null,.1f,1.55f);
            tracer.transform.localScale = new Vector3(.18f,.18f,4.1f);
            rounds.vapour = MakeVapour(mission.world);

            var sections = new List<Transform>(mission.courseSections);
            foreach (var section in sections)
            {
                if (!section.TryGetComponent<SpriteRenderer>(out var bank)) continue;
                bank.color = new Color(.86f,.92f,1f,.18f);
                bank.transform.localScale *= .66f;
                bank.transform.position += Vector3.down * 6f;
            }
            var rock = Paint("Snowline","Leidian/Alpine Rock",Color.white);
            var ridge = MakeRidge();
            for (int i = 0; i < 12; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float s = (23f+i*1.95f)*RailCourse.Speed;
                    var cliff = Draw("Fjord escarpment",mission.world,ridge,rock).transform;
                    cliff.SetPositionAndRotation(RailCourse.Point(s,side*(87f+16f*Mathf.Sin(i*.8f+side)),-50f),
                        RailCourse.Attitude(s));
                    cliff.localScale = new Vector3(side, .62f+.09f*Mathf.Sin(i*1.3f+side),1.06f);
                    sections.Add(cliff);
                }
            }

            var tunnel = MakeTunnelBay();
            var shell = (Material[])paint.Clone();
            shell[0] = Paint("Tunnel enamel","Leidian/Flight Metal",new Color(.36f,.40f,.33f),paint[0].mainTexture,.32f);
            shell[4] = Paint("Tunnel lamps","Leidian/Flight Metal",new Color(.94f,.84f,.58f),null,.2f,1.5f);
            var laser = Paint("Gate laser","Leidian/Flight Metal",new Color(1f,.19f,.065f),null,.14f,1.9f);
            var gates = new List<Transform>();
            for (int i = 0; i < 13; i++)
            {
                float s = 78f*RailCourse.Speed+i*36f;
                var bay = Draw("Tunnel bay",mission.world,tunnel,shell).transform;
                bay.SetPositionAndRotation(RailCourse.Point(s,0,0),RailCourse.Attitude(s));
                sections.Add(bay);
                if (i % 4 != 2) continue;
                var pivot = Child("Laser gate",bay).transform;
                pivot.localPosition = Vector3.up * 6.8f;
                int wires = i == 10 ? 4 : 1;
                for (int wire = 0; wire < wires; wire++)
                {
                    var bar = Draw("Crossing beam",pivot,Shape(PrimitiveType.Cube),laser).transform;
                    bar.localPosition = Vector3.up * (wire * 1.8f);
                    bar.localScale = new Vector3(64f,.22f,.22f);
                    Wall(pivot,bar.localPosition,new Vector3(64f,.30f,.30f));
                }
                gates.Add(pivot);
            }
            mission.tunnelBeams = gates.ToArray();
            mission.courseSections = sections.ToArray();
            var sky = mission.sky.GetComponent<Renderer>();
            sky.sharedMaterial = Paint("Coastal airspace","Leidian/Coastal Airspace",Color.white,
                AssetDatabase.LoadAssetAtPath<Texture2D>(M1SceneBuilder.Art+"FlightHorizons.jpg"));
            mission.courseSky = sky;
            mission.sky.localScale = new Vector3(8200f,6700f,1f);
        }

        static ParticleSystem MakeVapour(Transform parent)
        {
            var ps = Child("World vapour",parent).AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 1600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0f,.85f,1f,2.6f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.85f,0),new GradientAlphaKey(.68f,.43f),new GradientAlphaKey(0,1)});
            fade.color = gradient;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Paint("Billowing vapour","Leidian/Vapour Billow",Color.white);
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.maxParticleSize = .32f;
            return ps;
        }

        static Mesh MakeRidge()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int rows = 31, columns = 10;
            var grid = new Vector3[rows,columns];
            for (int row = 0; row < rows; row++)
            {
                float z = -56f+112f*row/(rows-1f);
                float peak = 86f + 19f*Mathf.Sin(z*.037f) + 9f*Mathf.Cos(z*.094f);
                for (int col = 0; col < columns; col++)
                {
                    float u = col/(columns-1f);
                    float height = Mathf.Sin(Mathf.PI*u)*(.83f+.17f*Mathf.PerlinNoise(z*.086f,col*.72f));
                    grid[row,col]=new Vector3(col*13f+4f*Mathf.Sin(z*.04f+u),height*peak,z);
                }
            }
            for (int row = 0; row < rows-1; row++)
                for (int col = 0; col < columns-1; col++)
                {
                    var a=grid[row,col]; var b=grid[row+1,col];
                    var c=grid[row+1,col+1]; var d=grid[row,col+1];
                    int start=vertices.Count;
                    vertices.AddRange(new[]{a,b,d,d,b,c});
                    for(int n=0;n<6;n++) triangles.Add(start+n);
                }
            string path=Dir+"Fjord ridge.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh) { mesh=new Mesh(); AssetDatabase.CreateAsset(mesh,path); }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Mesh MakeTunnelBay()
        {
            var kit = new Kit();
            // Faceted bulkheads leave the whole steering envelope inside the opening.
            for(int i=0;i<8;i++)
            {
                float a=(i+.5f)*Mathf.PI*.25f, b=a+Mathf.PI*.25f;
                var start=new Vector2(36f*Mathf.Cos(a),23f*Mathf.Sin(a));
                var end=new Vector2(36f*Mathf.Cos(b),23f*Mathf.Sin(b));
                var mid=(start+end)*.5f; var span=end-start;
                float angle=Mathf.Atan2(span.y,span.x)*Mathf.Rad2Deg;
                kit.Add(PrimitiveType.Cube,0,mid.x,mid.y,0,span.magnitude+.5f,1.2f,37f,angle);
                kit.Add(PrimitiveType.Cube,1,mid.x*.97f,mid.y*.97f,-16f,span.magnitude,1.5f,2f,angle);
                kit.Add(PrimitiveType.Cube,5,mid.x*.96f,mid.y*.96f,-14.8f,span.magnitude,.55f,.65f,angle);
                kit.Add(PrimitiveType.Cube,1,mid.x*.974f,mid.y*.974f,0,.31f,.55f,37f,angle);
                if (i%2==0)
                    kit.Add(PrimitiveType.Cube,4,mid.x*.95f,mid.y*.95f,0,.55f,.35f,13f,angle);
            }
            for (int side=-1;side<=1;side+=2)
            {
                kit.Add(PrimitiveType.Cube,5,side*13f,-20.65f,0,.36f,.1f,34f);
                kit.Add(PrimitiveType.Cube,4,side*24f,-15.5f,-10f,.28f,.28f,5f);
            }
            return kit.Save("Service tunnel");
        }
    }
}
#endif
