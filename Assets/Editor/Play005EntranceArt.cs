using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GraduationProject.EditorTools
{
    // Builds one preloaded mesh in entrance-local space; the door cut only switches its visibility.
    public static class Play005EntranceArt
    {
        public static void Build(GameObject decay)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            var random = new System.Random(805);
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Color Ink(float r, float g, float b) => new Color(r,g,b).linear;
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color tint)
            {
                indices.Add(vertices.Count); indices.Add(vertices.Count + 1); indices.Add(vertices.Count + 2);
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(tint); colors.Add(tint); colors.Add(tint);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                Tri(a,b,c,color); Tri(a,c,d,color);
            }

            var dust = Ink(.32f,.32f,.28f);
            var damp = Ink(.27f,.28f,.24f);
            var stain = Ink(.38f,.38f,.32f);
            var ink = Ink(.21f,.22f,.20f);
            // Alpha selects the finish of the baked surface in the entrance shader.
            Color Finish(float r, float g, float b, float kind)
            {
                var tint = Ink(r,g,b);
                tint.a = kind;
                return tint;
            }
            var plaster = Finish(.52f,.49f,.42f,.1f);
            var ceiling = Finish(.45f,.43f,.36f,.3f);
            var grit = Finish(.40f,.37f,.32f,.5f);
            var tornPaper = Finish(.59f,.54f,.43f,.7f);
            var backing = Finish(.24f,.21f,.17f,.7f);
            // Line the existing room, including the ceiling immediately behind the lintel.
            Quad(new(-.839f,2.334f,-.292f), new(.839f,2.334f,-.292f),
                new(.839f,2.334f,-4.075f), new(-.839f,2.334f,-4.075f), ceiling);
            Quad(new(-.839f,.004f,-.30f), new(.839f,.004f,-.30f),
                new(.839f,.004f,-1.37f), new(-.839f,.004f,-1.37f), grit);
            Quad(new(-.839f,.154f,-1.49f), new(.839f,.154f,-1.49f),
                new(.839f,.154f,-4.07f), new(-.839f,.154f,-4.07f), grit);
            Quad(new(-.839f,.16f,-4.074f), new(.839f,.16f,-4.074f),
                new(.839f,2.334f,-4.074f), new(-.839f,2.334f,-4.074f), plaster);
            foreach (int side in new[]{-1,1})
            {
                Vector3 Wall(float z,float y,float lift=0) => new(side*(.838f-lift),y,z);
                Quad(Wall(-.292f,.006f),Wall(-4.075f,.006f),Wall(-4.075f,2.334f),Wall(-.292f,2.334f),plaster);
                // A missing sheet exposes brown backing. Its ragged edge curls away from the wall.
                for (int sheet=0; sheet<3; sheet++)
                {
                    float near = -.38f - sheet*1.14f - (side<0 ? .17f : 0);
                    float width = Range(.43f,.76f);
                    float top = Range(1.9f,2.31f);
                    float drop = Range(.56f,1.22f);
                    for (int j=0; j<14; j++)
                    {
                        float u = j / 14f, v = (j+1) / 14f;
                        float Rip(float t) => top - drop*(.4f+.6f*Mathf.Sin(t*Mathf.PI)) +
                            .07f*Mathf.Sin(t*51+side) + .03f*Mathf.Sin(t*123);
                        Vector3 Edge(float t) => Wall(near-width*t,Rip(t),.005f);
                        Vector3 Fold(float t) => Wall(near-width*t,Rip(t)-.16f,
                            .025f+.15f*Mathf.Sin(t*Mathf.PI));
                        Quad(Wall(near-width*u,top,.003f),Wall(near-width*v,top,.003f),Edge(v),Edge(u),backing);
                        Quad(Edge(u),Edge(v),Fold(v),Fold(u),tornPaper);
                        if (j%5==1)
                            Tri(Fold(u),Fold(v),Fold(v)+new Vector3(-side*.03f,-.30f,.012f),tornPaper);
                    }
                }
            }
            // Wet ceiling paper hangs in long, uneven ribbons inside the entrance silhouette.
            for(int j=0;j<3;j++)
            {
                float x=-.68f+j*.5f, z=Range(-2.0f,-.60f), w=Range(.22f,.41f);
                float drop=Range(.14f,.27f);
                Vector3 Edge(float t)
                {
                    float drape = Mathf.Sin(t*Mathf.PI)*drop + .045f*Mathf.Sin(t*15+j);
                    return new Vector3(x+t*w+.03f,2.30f-drape,z-.23f-.09f*Mathf.Cos(t*11));
                }
                for(int k=0;k<11;k++)
                {
                    float u=k/11f,v=(k+1)/11f;
                    var a=new Vector3(x+u*w,2.33f,z); var b=new Vector3(x+v*w,2.33f,z);
                    Quad(a,b,Edge(v),Edge(u),tornPaper);
                    if(k%4==1) Tri(Edge(u),Edge(v),Edge(v)+new Vector3(.01f,-.08f,.01f),backing);
                }
            }
            // Water damage starts at the baseboard and breaks into irregular islands up the paper.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .836f;
                float previous = .29f;
                for (int j = 0; j < 58; j++)
                {
                    float z = -.31f - j * .064f;
                    float next = .25f + .8f * Mathf.PerlinNoise(j * .17f, side + 8) + Range(-.15f,.15f);
                    Quad(new(x,.20f,z),new(x,previous,z),new(x,next,z-.064f),new(x,.20f,z-.064f),stain);
                    float h = Range(.23f,next);
                    Tri(new(x*.998f,.20f,z),new(x*.998f,h,z-.028f),new(x*.998f,.20f,z-.11f),damp);
                    if (j % 5 == 0)
                        Tri(new(x,next,z),new(x,next+.28f,z-.05f),new(x*.97f,next-.05f,z-.09f),dust);
                    previous = next;
                }
            }
            // Dust on the cabinet, including the lip, and a trail of unopened post below the slot.
            Quad(new(-.837f,.89f,-.76f),new(-.43f,.89f,-.76f),new(-.43f,.89f,-1.78f),new(-.837f,.89f,-1.78f),dust);
            for (int j = 0; j < 73; j++)
            {
                float z = Range(-2.7f, -.33f);
                float x = Range(z < -1.8f ? -.64f : -.30f,.60f);
                float y = (z < -1.41f ? .164f : .013f) + .0007f * j;
                var rotation = Quaternion.Euler(0, Range(-70,70), 0);
                Vector3 P(float dx,float dz,float lift=0) => new Vector3(x,y+lift,z) + rotation * new Vector3(dx,0,dz);
                float shade = Range(.45f,.71f);
                var paper = Ink(shade, shade*.96f, shade*.82f);
                Quad(P(-.105f,-.059f),P(-.105f,.059f),P(.105f,.059f),P(.105f,-.059f),paper);
                Tri(P(-.103f,.058f,.001f),P(.103f,.058f,.001f),P(0,-.019f,.002f),paper*.76f);
                Quad(P(.061f,-.050f,.003f),P(.061f,-.027f,.003f),P(.084f,-.027f,.003f),P(.084f,-.050f,.003f),ink);
            }

            // The clock has a corroded bezel, twelve index marks and two fixed hands.
            var center = new Vector3(.43f,1.65f,-4.07f);
            Vector3 Dial(float radius,float angle,float depth) =>
                center + new Vector3(Mathf.Sin(angle)*radius,Mathf.Cos(angle)*radius,depth);
            for (int j = 0; j < 48; j++)
            {
                float a = j * Mathf.PI / 24, b = (j+1)*Mathf.PI/24;
                Tri(center,Dial(.205f,a,0),Dial(.205f,b,0),ink);
                Tri(center+Vector3.forward*.003f,Dial(.181f,a,.003f),Dial(.181f,b,.003f),Ink(.66f,.64f,.54f));
                if (j%4 == 0) Quad(Dial(.147f,a-.023f,.005f),Dial(.171f,a-.023f,.005f),
                    Dial(.171f,a+.023f,.005f),Dial(.147f,a+.023f,.005f),ink);
            }
            foreach (float angle in new[]{2.88f,5.18f})
                Tri(Dial(.011f,angle-1.57f,.007f),Dial(.011f,angle+1.57f,.007f),Dial(angle>4?.09f:.142f,angle,.007f),ink);

            // A toppled planter exposes its hollow mouth. Dry stems lie across the mail.
            var mouth=new Vector3(.29f,.308f,-1.77f);
            var axis=new Vector3(.88f,.15f,.43f).normalized;
            var rimUp=Vector3.Cross(axis,Vector3.Cross(Vector3.up,axis)).normalized;
            var rimSide=Vector3.Cross(axis,rimUp);
            var clay=Ink(.41f,.31f,.23f);
            Vector3 Rim(float angle,float radius,float along) =>
                mouth+axis*along+(rimUp*Mathf.Cos(angle)+rimSide*Mathf.Sin(angle))*radius;
            for(int j=0;j<24;j++)
            {
                float a=j*Mathf.PI/12, b=(j+1)*Mathf.PI/12;
                Quad(Rim(a,.14f,0),Rim(b,.14f,0),Rim(b,.10f,-.23f),Rim(a,.10f,-.23f),clay);
                Quad(Rim(a,.14f,0),Rim(b,.14f,0),Rim(b,.121f,.004f),Rim(a,.121f,.004f),dust);
                Tri(Rim(a,.121f,.004f),Rim(b,.121f,.004f),mouth-axis*.11f,ink*.55f);
            }
            for(int j=0;j<11;j++)
            {
                var root=mouth+rimSide*Range(-.075f,.075f);
                var bend=root+new Vector3(Range(-.13f,.19f),Range(.04f,.22f),Range(.17f,.26f));
                var tip=bend+new Vector3(Range(-.19f,.18f),-.16f,Range(.07f,.21f));
                Quad(root,root+Vector3.right*.008f,bend+Vector3.right*.005f,bend,backing);
                Tri(bend,bend+Vector3.right*.005f,tip,backing);
                Tri(bend,tip+Vector3.right*.019f,tip-Vector3.up*.035f,clay);
            }

            // Dusty strands sag across the near corner between the jamb and the ceiling.
            var corner = new Vector3(-.82f,2.18f,-.34f);
            var fan = new Vector3[9];
            for (int j=0;j<fan.Length;j++)
            {
                float t=j/(float)(fan.Length-1);
                fan[j]=new Vector3(-.81f+.72f*Mathf.Sin(t*Mathf.PI*.5f),
                    1.41f+.90f*t,-.39f-.32f*t);
                var tip=fan[j];
                Quad(corner,corner+Vector3.up*.002f,tip+Vector3.up*.003f,tip,dust);
                if (j==0) continue;
                for(int ring=1;ring<8;ring++)
                {
                    var left=Vector3.Lerp(corner,fan[j-1],ring/8f);
                    var right=Vector3.Lerp(corner,tip,ring/8f);
                    var sag=(left+right)*.5f-Vector3.up*(.008f*ring/8);
                    Quad(left,left+Vector3.up*.0024f,sag+Vector3.up*.0024f,sag,dust);
                    Quad(sag,sag+Vector3.up*.0024f,right+Vector3.up*.0024f,right,dust);
                }
            }

            const string meshPath = "Assets/Models/AbandonedEntrance.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool create = mesh == null;
            if (create) mesh = new Mesh { name = "積もった郵便と壁の傷み" };
            else mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0); mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh,meshPath);
            else EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            if (!decay.TryGetComponent<MeshFilter>(out var filter)) filter = decay.AddComponent<MeshFilter>();
            if (!decay.TryGetComponent<MeshRenderer>(out var renderer)) renderer = decay.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/AbandonedEntrance.mat");
        }
    }
}
