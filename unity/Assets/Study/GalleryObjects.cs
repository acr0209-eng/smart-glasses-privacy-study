using UnityEngine;

namespace FieldStudy {
    public sealed partial class Gallery {
        GameObject SurfaceMesh(string name,Vector3 at,Vector3[,] grid,string finish) {
            int rows=grid.GetLength(0), cols=grid.GetLength(1);
            var vertices=new Vector3[rows*cols];var faces=new int[(rows-1)*(cols-1)*6];
            int face=0;
            for(int r=0;r<rows;r++) for(int c=0;c<cols;c++) {
                int k=r*cols+c;vertices[k]=grid[r,c];
                if(r+1==rows||c+1==cols) continue;
                faces[face++]=k;faces[face++]=k+1;faces[face++]=k+cols;
                faces[face++]=k+1;faces[face++]=k+cols+1;faces[face++]=k+cols;
            }
            var mesh=new Mesh {name=name,vertices=vertices,triangles=faces};
            mesh.RecalculateNormals();mesh.RecalculateBounds();exhibitMeshes.Add(mesh);
            var o=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            o.transform.SetParent(room.transform,false);o.transform.position=at;
            o.GetComponent<MeshFilter>().sharedMesh=mesh;
            o.GetComponent<MeshRenderer>().sharedMaterial=Paint(finish);
            return o;
        }
        Vector3 LoopPoint(float angle,bool knot) {
            if(!knot)return new Vector3(.48f*Mathf.Cos(angle),.46f*Mathf.Sin(angle),0);
            float r=.47f+.16f*Mathf.Cos(3*angle);
            return new Vector3(r*Mathf.Cos(2*angle),r*Mathf.Sin(2*angle),.21f*Mathf.Sin(3*angle));
        }
        GameObject Loop(bool knot,Vector3 center,string color) {
            var grid=new Vector3[145,21];
            for(int i=0;i<=144;i++) {
                float t=2*Mathf.PI*i/144;
                Vector3 p=LoopPoint(t,knot), axis=(LoopPoint(t+.001f,knot)-LoopPoint(t-.001f,knot)).normalized;
                Vector3 n=Vector3.Cross(axis,Vector3.forward).normalized,b=Vector3.Cross(axis,n);
                for(int j=0;j<=20;j++) {
                    float a=2*Mathf.PI*j/20;
                    grid[i,j]=p+n*(.089f*Mathf.Cos(a))+b*(.11f*Mathf.Sin(a));
                }
            }
            return SurfaceMesh(knot?"Bronze continuous knot":"Bent metal band",center,grid,color);
        }
        void Vessel(Vector3 basePoint,float scale,string clay) {
            var grid=new Vector3[43,65];
            for(int i=0;i<43;i++) {
                float u=i/38f, h=Mathf.Min(u,1);
                float radius=.19f+.24f*Mathf.Sin(Mathf.PI*h)+.06f*Mathf.Sin(2*Mathf.PI*h)
                    +.012f*Mathf.Cos(48*Mathf.PI*h)+.056f*Mathf.Exp(-90*(1-h)*(1-h));
                if(i>38) {radius*=1-(i-38)*.19f; h-=.045f*(i-38);}
                for(int j=0;j<=64;j++) {
                    float a=-2*Mathf.PI*j/64;
                    grid[i,j]=scale*new Vector3(radius*Mathf.Cos(a),h*1.05f,radius*Mathf.Sin(a));
                }
            }
            SurfaceMesh("Wheel-thrown vessel",basePoint,grid,clay);
        }
        void Exhibit(Trial t) {
            if(t.zone==6) {
                Shape(PrimitiveType.Sphere,"Wooden hull",new Vector3(0,.98f,5),new Vector3(1.5f,.33f,.52f),"8C5638");
                Box("Mast",0,1.55f,5,.045f,1.2f,.045f,"806348");
                var sail=new Mesh();
                sail.vertices=new[]{new Vector3(.04f,1.23f,4.98f),new Vector3(.04f,2.12f,4.98f),new Vector3(.72f,1.23f,4.98f)};
                sail.triangles=new[]{0,1,2,2,1,0};sail.RecalculateNormals();sail.RecalculateBounds();
                var cloth=new GameObject("Triangular sail",typeof(MeshFilter),typeof(MeshRenderer));
                cloth.transform.SetParent(room.transform,false);cloth.GetComponent<MeshFilter>().sharedMesh=sail;
                cloth.GetComponent<MeshRenderer>().sharedMaterial=Paint("EEE5C7");exhibitMeshes.Add(sail);return;
            }
            if(t.zone==7) {
                Box("Planet mount",0,1.03f,5,.08f,.48f,.08f,"574D4B");
                Shape(PrimitiveType.Sphere,"Planet",new Vector3(0,1.52f,5),new Vector3(.79f,.79f,.79f),"C19A66");
                for(int i=0;i<48;i++){
                    float a=i*Mathf.PI/24;
                    var segment=Box("Planet ring",.77f*Mathf.Cos(a),1.52f+.20f*Mathf.Cos(a)+.12f*Mathf.Sin(a),5+.43f*Mathf.Sin(a),.16f,.045f,.12f,"D9C392");
                    segment.transform.rotation=Quaternion.Euler(0,-i*7.5f,0);
                }
                return;
            }
            if(t.zone==4) {
                for(int i=0;i<5;i++) {
                    float x=(i-2)*.19f,h=1.1f-.26f*Mathf.Abs(i-2);
                    var crystal=new Vector3[4,7];
                    for(int side=0;side<=6;side++) {
                        float a=side*Mathf.PI/3;
                        Vector3 rim=new Vector3(.15f*Mathf.Cos(a),0,.15f*Mathf.Sin(a));
                        crystal[0,side]=rim;
                        crystal[1,side]=rim+new Vector3(x*.35f,h*.73f,0);
                        crystal[2,side]=new Vector3(x*.42f,h,0);
                        crystal[3,side]=crystal[2,side];
                    }
                    SurfaceMesh("Quartz crystal",new Vector3(x,.83f,4.99f+.14f*(i%2)),crystal,i%2==0?"C7DCCB":"95BEC0");
                }
                return;
            }
            if(t.zone==5) {
                Box("Bridge deck",0,1.50f,5,1.55f,.10f,.55f,"8C6653");
                foreach(float z in new[]{4.78f,5.22f}) {
                    for(int i=0;i<13;i++) {
                        float a=(i+.5f)*Mathf.PI/13;
                        var block=Box("Arch stone",.69f*Mathf.Cos(a),.83f+.62f*Mathf.Sin(a),z,.18f,.16f,.14f,"C0A58C");
                        block.transform.rotation=Quaternion.Euler(0,0,a*Mathf.Rad2Deg-90);
                    }
                }
                return;
            }
            var bronze=Paint("B58B50");bronze.SetFloat("_Metallic",.36f);bronze.SetFloat("_Glossiness",.51f);
            Vector3 center=new Vector3(0,1.43f,5.05f);
            if(t.zone==0) {Loop(true,center,"B58B50").transform.rotation=Quaternion.Euler(8,18+8*t.variant,-12);return;}
            if(t.zone==1) {
                Loop(false,center+Vector3.left*.22f,"B58B50").transform.rotation=Quaternion.Euler(5,28,-15);
                Loop(false,center+Vector3.right*.24f,"325C5B").transform.rotation=Quaternion.Euler(12,-43,26);return;
            }
            if(t.zone==3) {
                Vessel(new Vector3(-.22f,.83f,5.10f),.95f,"9B5740");
                Vessel(new Vector3(.38f,.83f,4.99f),.60f,"859D8D");return;
            }
            // A gallery camera on the plinth, under the framed landscape.
            Box("Camera leatherette",0,1.11f,5.06f,.93f,.54f,.48f,"333D3B");
            Box("Camera top plate",0,1.41f,5.06f,.94f,.085f,.48f,"B8B9AA");
            Box("Viewfinder hood",.16f,1.51f,5.06f,.28f,.15f,.30f,"45504D");
            var lens=Shape(PrimitiveType.Cylinder,"Lens barrel",new Vector3(0,1.13f,4.76f),
                new Vector3(.41f,.11f,.41f),"A1A69A");lens.transform.rotation=Quaternion.Euler(90,0,0);
            var glass=Shape(PrimitiveType.Cylinder,"Lens glass",new Vector3(0,1.13f,4.64f),
                new Vector3(.32f,.015f,.32f),"203635");glass.transform.rotation=lens.transform.rotation;
        }
    }
}
