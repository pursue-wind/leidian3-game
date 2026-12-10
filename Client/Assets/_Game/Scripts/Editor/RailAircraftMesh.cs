#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace Leidian.Editor
{
    // Sections run from the exhaust towards the nose (+Z). Each skin is a closed
    // volume, including the underside visible during a full aileron roll.
    internal sealed class RailAircraftMesh
    {
        internal const int Alloy=0, Graphite=1, Glass=2, Blue=3, Glow=4, Strut=5;
        readonly List<Vector3> verts=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int>[] groups={new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>()};

        void Face(int material,params Vector3[] corners)
        {
            Vector3 n=Vector3.Cross(corners[1]-corners[0],corners[2]-corners[0]).normalized;
            int first=verts.Count;
            for(int i=0;i<corners.Length;i++)
            {
                var p=corners[i];verts.Add(p);
                var tex=Mathf.Abs(n.y)>.55f?new Vector2(p.x,p.z): Mathf.Abs(n.x)>.55f?new Vector2(p.z,p.y):new Vector2(p.x,p.y);
                uv.Add(tex*.29f);
            }
            for(int i=1;i<corners.Length-1;i++)groups[material].AddRange(new[]{first,first+i,first+i+1});
        }

        // Ring parameters are (Z, half-width, half-height, vertical offset).
        void Pod(int material,float x,int sides,params Vector4[] rings)
        {
            Vector3[] prev=null;
            foreach(var r in rings)
            {
                var row=new Vector3[sides];
                for(int j=0;j<sides;j++) {float a=j*Mathf.PI*2/sides;row[j]=new Vector3(x+Mathf.Cos(a)*r.y,r.w+Mathf.Sin(a)*r.z,r.x);}
                for(int j=0;j<sides;j++)
                {
                    int k=(j+1)%sides;
                    if(prev==null) Face(material,new Vector3(x,r.w,r.x),row[k],row[j]);
                    else Face(material,prev[j],prev[k],row[k],row[j]);
                }
                prev=row;
            }
            var end=rings[rings.Length-1];
            for(int j=0;j<sides;j++) Face(material,new Vector3(x,end.w,end.x),prev[j],prev[(j+1)%sides]);
        }
        static Vector4 R(float z,float w,float h,float y=0){return new Vector4(z,w,h,y);}
        void Wing(int side,float span,float endZ,float front,float rear,float y,float thickness,int mat)
        {
            Vector3 a=new Vector3(side*.45f,y,front), b=new Vector3(side*span,y-.17f,endZ),
                c=b+Vector3.back*.67f,d=new Vector3(side*.70f,y,rear), e=Vector3.down*thickness;
            if(side==1){Face(mat,a,b,c,d);Face(mat,d+e,c+e,b+e,a+e);}
            else {Face(mat,d,c,b,a);Face(mat,a+e,b+e,c+e,d+e);}
            Face(Graphite,a,a+e,b+e,b);Face(Strut,b,b+e,c+e,c);Face(Graphite,c,c+e,d+e,d);
        }
        void Fin(float side)
        {
            Vector3 a=new Vector3(side*.87f,.30f,-1.95f),b=a+new Vector3(side*.44f,1.45f,-.65f),
                c=b+Vector3.forward*.52f,d=a+Vector3.forward*1.85f,e=Vector3.right*.115f;
            Face(Alloy,a,b,c,d);Face(Alloy,d+e,c+e,b+e,a+e);Face(Blue,b,b+e,c+e,c);Face(Strut,a,a+e,b+e,b);Face(Graphite,c,c+e,d+e,d);
        }
        static Mesh FinalizeMesh(RailAircraftMesh b,string path)
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
            mesh.Clear();mesh.SetVertices(b.verts);mesh.SetUVs(0,b.uv);mesh.subMeshCount=b.groups.Length;
            for(int i=0;i<b.groups.Length;i++)mesh.SetTriangles(b.groups[i],i);
            mesh.RecalculateNormals();
            var normals=mesh.normals;var smooth=(Vector3[])normals.Clone();
            var shared=new Dictionary<Vector3,List<int>>();
            for(int i=0;i<b.verts.Count;i++){
                if(!shared.TryGetValue(b.verts[i],out var ids))shared[b.verts[i]]=ids=new List<int>(4);
                ids.Add(i);
            }
            foreach(var ids in shared.Values)foreach(int i in ids){
                Vector3 n=Vector3.zero;
                foreach(int j in ids)if(Vector3.Dot(normals[i],normals[j])>.7f)n+=normals[j];
                smooth[i]=n.normalized;
            }
            mesh.normals=smooth;mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
        }
        internal static Mesh Build(string path,bool enemy)
        {
            var b=new RailAircraftMesh();
            b.Pod(Alloy,0,12,R(-2.25f,.53f,.44f),R(-1.4f,.90f,.65f),R(.45f,.92f,.60f),R(2.05f,.56f,.42f),R(3.8f,.045f,.07f,.04f));
            b.Pod(Glass,0,14,R(-.72f,.42f,.14f,.55f),R(-.31f,.52f,.43f,.63f),R(.85f,.46f,.50f,.60f),R(1.72f,.18f,.17f,.44f));
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*.83f;
                b.Wing(side,enemy?3.8f:4.85f,-1.04f,1.82f,-1.74f,0,.20f,Alloy);
                b.Wing(side,2.24f,-2.37f,-.94f,-2.47f,.05f,.11f,Alloy);
                b.Pod(Alloy,x,12,R(-2.4f,.45f,.43f),R(-1.7f,.62f,.54f),R(.62f,.50f,.45f),R(1.42f,.32f,.3f));
                b.Pod(Graphite,x,16,R(-2.72f,.40f,.39f),R(-2.58f,.50f,.48f),R(-2.39f,.45f,.43f));
                b.Pod(Graphite,x,20,R(-2.735f,.36f,.36f),R(-2.723f,.31f,.31f));
                for(int i=0;i<3;i++)b.Pod(Strut,x,16,R(-2.53f+i*.12f,.49f,.46f),R(-2.505f+i*.12f,.49f,.46f));
                b.Pod(Strut,side*2.67f,10,R(-1.62f,.16f,.15f,-.18f),R(.26f,.20f,.18f,-.18f),R(.86f,.03f,.04f,-.18f));
                b.Fin(side);
                Vector3 p=new Vector3(side*2.7f,.003f,-.14f);
                b.Face(Blue,p,p+new Vector3(side*.95f,-.024f,-.33f),p+new Vector3(side*.84f,-.022f,-.52f),p+Vector3.back*.19f);
            }
            return FinalizeMesh(b,path);
        }
        internal static Mesh BuildDisplayFighter(string path)
        {
            var b = new RailAircraftMesh();
            b.Pod(Alloy, 0, 14, R(-2.32f,.56f,.28f), R(-1.1f,1.04f,.39f),
                R(.8f,.84f,.44f), R(2.25f,.43f,.36f), R(3.4f,.29f,.24f));
            b.Pod(Strut, 0, 12, R(3.39f,.29f,.24f), R(4.28f,.025f,.035f));
            b.Pod(Glass, 0, 16, R(-.08f,.39f,.09f,.43f), R(.4f,.46f,.40f,.47f),
                R(1.23f,.41f,.43f,.47f), R(1.95f,.29f,.27f,.39f), R(2.38f,.12f,.09f,.33f));
            b.Pod(Graphite, 0, 16, R(1.19f,.415f,.435f,.47f), R(1.24f,.412f,.435f,.47f));
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * .83f;
                b.Wing(s, 1.92f, .12f, 2.12f, -1.83f, .06f, .23f, Alloy);
                b.Wing(s, 4.82f, -1.08f, 1.4f, -1.91f, -.04f, .13f, Alloy);
                b.Wing(s, 2.34f, -2.56f, -.8f, -2.42f, -.03f, .12f, Alloy);
                b.Pod(Alloy, x, 12, R(-2.44f,.44f,.43f), R(-1.64f,.54f,.51f),
                    R(.44f,.51f,.47f), R(1.13f,.39f,.34f,-.06f));
                b.Pod(Graphite, x, 12, R(1.13f,.36f,.31f,-.06f), R(1.18f,.34f,.27f,-.06f));
                b.Pod(Graphite, x, 16, R(-2.73f,.39f,.39f), R(-2.48f,.47f,.45f), R(-2.36f,.44f,.43f));
                b.Pod(Strut, x, 16, R(-2.53f,.465f,.451f), R(-2.49f,.469f,.452f));
                // Black twin tails with a narrow red cap, visible from either side in a roll.
                var a = new Vector3(x,.25f,-2.17f);
                var tip = a + new Vector3(s*.44f,1.65f,-.54f);
                var lip = Vector3.right * .08f;
                var front = tip + Vector3.forward * .58f;
                var root = a + Vector3.forward * 1.55f;
                b.Face(Graphite,a,tip,front,root);
                b.Face(Graphite,root+lip,front+lip,tip+lip,a+lip);
                b.Face(Blue,tip,tip+lip,front+lip,front);
                var stripe = new Vector3(0,-.14f,.06f);
                b.Face(Blue,tip,front,front+stripe,tip+stripe);
                b.Face(Blue,tip+lip,tip+lip+stripe,front+lip+stripe,front+lip);
                b.Face(Strut,front,front+lip,root+lip,root);
                var cap = new Vector3(s*4.82f,-.202f,-1.08f);
                b.Face(Blue,cap,cap+Vector3.back*.67f,cap+new Vector3(-s*.42f,.023f,-.65f),
                    cap+new Vector3(-s*.42f,.023f,.23f));
            }
            return FinalizeMesh(b,path);
        }

        internal static Mesh BuildArcadeRocket(string path)
        {
            var b = new RailAircraftMesh();
            b.Pod(Alloy,0,8,R(-1f,.14f,.14f),R(.67f,.14f,.14f),R(1.25f,.02f,.02f));
            b.Pod(Glow,0,8,R(-1.17f,.12f,.12f),R(-.99f,.14f,.14f));
            for (int i = 0; i < 4; i++)
            {
                var direction = Quaternion.Euler(0,0,i*90f) * Vector3.up;
                b.Face(Graphite,direction*.12f+Vector3.back*.32f,direction*.43f+Vector3.back*.96f,
                    direction*.12f+Vector3.back*.92f);
            }
            return FinalizeMesh(b,path);
        }

        internal static Mesh BuildSwarmDrone(string path)
        {
            var b=new RailAircraftMesh();
            b.Pod(Graphite,0,8,R(-1.35f,.28f,.22f),R(0f,.52f,.34f),R(1.65f,.18f,.14f),R(2.35f,.03f,.03f));
            b.Pod(Glow,0,8,R(-1.42f,.24f,.20f),R(-1.25f,.32f,.26f));
            b.Pod(Glass,0,8,R(.2f,.26f,.16f,.26f),R(1.05f,.16f,.12f,.22f));
            for(int side=-1;side<=1;side+=2)
            {
                b.Wing(side,2.45f,.95f,1.05f,-1.15f,0,.14f,Alloy);
                b.Wing(side,1.45f,-1.35f,-.25f,-1.35f,.22f,.10f,Blue);
            }
            return FinalizeMesh(b,path);
        }
        internal static Mesh BuildGunship(string path)
        {
            var b=new RailAircraftMesh();
            // Heavy armored central fuselage + twin engine booms + dorsal cannon
            b.Pod(Alloy,0,10,R(-3.6f,1.45f,.95f),R(-1.2f,1.85f,1.25f),R(2.4f,1.55f,1.05f),R(4.2f,.55f,.45f));
            b.Pod(Glass,0,10,R(.6f,.95f,.45f,1.05f),R(2.5f,.75f,.38f,.95f),R(3.5f,.25f,.18f,.65f));
            b.Pod(Graphite,0,8,R(-1.5f,.48f,.42f,1.45f),R(1.8f,.38f,.35f,1.45f),R(3.2f,.22f,.22f,1.45f));
            b.Pod(Glow,0,10,R(-3.75f,.85f,.55f),R(-3.45f,1.05f,.68f));
            for(int side=-1;side<=1;side+=2)
            {
                float bx=side*3.25f;
                b.Wing(side,6.4f,-1.6f,2.2f,-2.8f,.1f,.42f,Alloy);
                b.Wing(side,5.2f,-2.4f,1.2f,-2.6f,-.45f,.28f,Strut);
                b.Pod(Alloy,bx,10,R(-3.9f,.75f,.72f),R(-.4f,.92f,.85f),R(2.9f,.68f,.62f),R(4.1f,.22f,.22f));
                b.Pod(Glow,bx,12,R(-4.05f,.62f,.60f),R(-3.78f,.72f,.70f));
                b.Pod(Blue,side*5.3f,8,R(-1.8f,.34f,.30f,-.2f),R(1.6f,.36f,.32f,-.2f),R(2.8f,.15f,.15f,-.2f));
            }
            return FinalizeMesh(b,path);
        }
        internal static Mesh BuildWingmanDrone(string path)
        {
            var b=new RailAircraftMesh();
            b.Pod(Alloy,0,8,R(-1.05f,.30f,.24f),R(.15f,.42f,.30f),R(1.45f,.10f,.10f));
            b.Pod(Glow,0,8,R(-1.15f,.24f,.22f),R(-.95f,.30f,.26f));
            b.Pod(Blue,0,8,R(.25f,.22f,.18f,.24f),R(.95f,.14f,.12f,.20f));
            for(int side=-1;side<=1;side+=2)
                b.Wing(side,1.45f,-.75f,.75f,-.92f,0,.09f,Strut);
            return FinalizeMesh(b,path);
        }
        internal static Mesh BuildTurret(string path)
        {
            var b=new RailAircraftMesh();
            b.Pod(Graphite,0,10,R(-1.6f,2.1f,1.3f,-1.2f),R(1.6f,2.1f,1.3f,-1.2f));
            b.Pod(Alloy,0,12,R(-1.8f,1.65f,1.45f,.2f),R(0f,1.95f,1.55f,.35f),R(1.8f,1.45f,1.25f,.2f));
            b.Pod(Glow,0,10,R(1.4f,.72f,.72f,.45f),R(2.15f,.58f,.58f,.45f));
            for(int side=-1;side<=1;side+=2)
                b.Pod(Strut,side*1.25f,8,R(-.4f,.34f,.34f,.6f),R(3.6f,.26f,.26f,.6f));
            return FinalizeMesh(b,path);
        }
        internal static Mesh BuildDreadnought(string path)
        {
            var b=new RailAircraftMesh();
            // Massive flying battleship carrier hull
            b.Pod(Alloy,0,12,R(-11f,4.5f,2.6f),R(-4f,6.2f,3.4f),R(5f,5.6f,3.1f),R(12.5f,2.4f,1.6f),R(15.5f,.6f,.4f));
            // Armored command tower + glowing bridge visor
            b.Pod(Strut,0,10,R(-3.5f,2.4f,2.2f,3.8f),R(2.5f,2.2f,2.0f,3.8f),R(4.8f,1.2f,1.1f,3.3f));
            b.Pod(Glass,0,10,R(2.2f,1.9f,.75f,4.3f),R(4.2f,1.3f,.55f,4.1f));
            // Glowing underside & rear fusion reactors
            b.Pod(Glow,0,12,R(-11.8f,2.8f,1.8f),R(-10.5f,3.2f,2.0f));
            b.Pod(Glow,0,12,R(-1f,2.2f,1.4f,-2.8f),R(4f,2.2f,1.4f,-2.8f));
            for(int side=-1;side<=1;side+=2)
            {
                // Huge swept carrier flight decks + twin side engine nacelles
                b.Wing(side,16.5f,-5.5f,7.5f,-8.5f,.4f,1.15f,Alloy);
                b.Wing(side,13.0f,-7.5f,4.0f,-7.5f,-1.4f,.75f,Strut);
                b.Pod(Alloy,side*8.6f,10,R(-10.5f,2.1f,1.9f),R(0f,2.6f,2.3f),R(8.5f,1.8f,1.6f),R(11.5f,.7f,.6f));
                b.Pod(Glow,side*8.6f,12,R(-11.2f,1.7f,1.6f),R(-10.2f,1.9f,1.8f));
                b.Pod(Blue,side*13.8f,8,R(-5.5f,.9f,.75f,.2f),R(3.5f,.95f,.80f,.2f),R(6.2f,.35f,.35f,.2f));
                // Dorsal twin heavy turrets
                b.Pod(Graphite,side*5.2f,8,R(-1.5f,.9f,.9f,2.6f),R(3.8f,.55f,.55f,2.6f));
            }
            return FinalizeMesh(b,path);
        }
    }
}
#endif
