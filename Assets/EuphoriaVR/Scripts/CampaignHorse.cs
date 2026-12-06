using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Connected implicit surface, authored proportions in metres; no mounting or riding.
    public sealed class CampaignHorse:MonoBehaviour {
        public static readonly Vector3 NeckPivot=new Vector3(0,1.40f,.48f),HeadPivot=new Vector3(0,1.91f,1.05f);
        static Mesh sharedCoat;
        SkinnedMeshRenderer skin;Transform neck,head,tail;Transform[] ears=new Transform[2],eyes=new Transform[2];
        float phase,elapsed;Quaternion neckRest,headRest;Camera viewer;
        struct Form {public Vector3 c,r;public float cos,sin,k;public Form(Vector3 c,Vector3 r,float angle,float k){this.c=c;this.r=r;cos=Mathf.Cos(angle*Mathf.Deg2Rad);sin=Mathf.Sin(angle*Mathf.Deg2Rad);this.k=k;}}
        static List<Form> Anatomy(){
            var f=new List<Form>();
            void E(float z,float y,float x,float rz,float ry,float rx,float a,float k){f.Add(new Form(new Vector3(x,y,z),new Vector3(rx,ry,rz),a,k));}
            E(-.10f,1.20f,0,.85f,.37f,.32f,0,.08f);E(-.37f,1.17f,0,.56f,.39f,.33f,0,.07f);
            E(.51f,1.30f,0,.34f,.43f,.31f,-13,.07f);E(-.75f,1.26f,0,.40f,.37f,.32f,12,.08f);
            E(.37f,1.50f,0,.37f,.16f,.25f,0,.07f);E(.75f,1.62f,0,.53f,.24f,.22f,58,.12f);
            E(.92f,1.82f,0,.41f,.19f,.17f,65,.08f);E(1.10f,1.98f,0,.24f,.22f,.16f,-20,.06f);
            E(1.25f,1.79f,0,.36f,.155f,.13f,-52,.05f);E(1.45f,1.56f,0,.20f,.14f,.145f,-22,.045f);E(1.08f,1.79f,0,.17f,.19f,.17f,-40,.05f);
            foreach(float side in new[]{-1f,1f}){
                float x=side*.215f;
                E(.54f,1.19f,x,.20f,.35f,.15f,-9,.075f);E(.60f,.86f,x,.104f,.29f,.082f,0,.055f);
                E(.62f,.60f,x,.076f,.135f,.072f,0,.04f);E(.61f,.36f,x,.053f,.255f,.053f,2,.035f);E(.62f,.14f,x,.076f,.12f,.071f,0,.03f);
                E(-.77f,1.13f,x,.24f,.32f,.17f,-30,.075f);E(-.57f,.83f,x,.12f,.27f,.086f,25,.055f);
                E(-.71f,.65f,x,.075f,.19f,.066f,-35,.04f);E(-.86f,.46f,x,.067f,.13f,.066f,0,.035f);
                E(-.80f,.27f,x,.051f,.21f,.052f,10,.03f);E(-.75f,.14f,x,.076f,.12f,.072f,0,.03f);
            }return f;
        }
        static float Field(Vector3 p,List<Form> forms){
            float a=100;
            foreach(var f in forms){
                Vector3 d=p-f.c;
                float z=d.z*f.cos+d.y*f.sin,y=-d.z*f.sin+d.y*f.cos;
                float v=Mathf.Sqrt(d.x*d.x/(f.r.x*f.r.x)+y*y/(f.r.y*f.r.y)+z*z/(f.r.z*f.r.z));
                float dist=(v-1)*Mathf.Min(f.r.x,Mathf.Min(f.r.y,f.r.z));
                float h=Mathf.Max(f.k-Mathf.Abs(a-dist),0)/f.k;
                a=Mathf.Min(a,dist)-h*h*f.k*.25f;
            }return a;
        }
        public static Mesh CreateCoatMesh(){
            const float step=.0375f;const int nx=30,ny=67,nz=85;
            Vector3 origin=new Vector3(-.54375f,-.10f,-1.38f);
            var forms=Anatomy();int Grid(int x,int y,int z)=>(z*ny+y)*nx+x;
            int Cell(int x,int y,int z)=>(z*(ny-1)+y)*(nx-1)+x;
            Vector3 P(int x,int y,int z)=>origin+new Vector3(x,y,z)*step;
            var field=new float[nx*ny*nz];
            for(int z=0;z<nz;z++)for(int y=0;y<ny;y++)for(int x=0;x<nx;x++)field[Grid(x,y,z)]=Field(P(x,y,z),forms);
            var cell=new int[(nx-1)*(ny-1)*(nz-1)];for(int i=0;i<cell.Length;i++)cell[i]=-1;
            var v=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var weights=new List<BoneWeight>();var breathe=new List<Vector3>();
            var corner=new float[8];var pos=new Vector3[8];int[] edges={0,1,2,3,4,5,6,7,0,2,1,3,4,6,5,7,0,4,1,5,2,6,3,7};
            for(int z=0;z<nz-1;z++)for(int y=0;y<ny-1;y++)for(int x=0;x<nx-1;x++){
                int neg=0;for(int i=0;i<8;i++){int a=x+(i&1),b=y+((i>>1)&1),c=z+((i>>2)&1);corner[i]=field[Grid(a,b,c)];pos[i]=P(a,b,c);if(corner[i]<0)neg++;}
                if(neg==0||neg==8)continue;
                Vector3 p=Vector3.zero;int n=0;
                for(int i=0;i<edges.Length;i+=2){int a=edges[i],b=edges[i+1];if((corner[a]<0)==(corner[b]<0))continue;p+=Vector3.Lerp(pos[a],pos[b],corner[a]/(corner[a]-corner[b]));n++;}
                if(n==0)continue;p/=n;cell[Cell(x,y,z)]=v.Count;v.Add(p);
                float neckW=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.99f,p.z))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.22f,1.70f,p.y));
                float headW=neckW*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.01f,1.34f,p.z));
                weights.Add(new BoneWeight{boneIndex0=0,weight0=1-neckW,boneIndex1=1,weight1=neckW-headW,boneIndex2=2,weight2=headW});
                uv.Add(new Vector2(Mathf.Atan2(p.x,p.y-1.20f)/Mathf.PI*.5f+.5f,p.z*.65f+p.y*.33f));
                float dark=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.18f,p.y));float muzzle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.25f,1.58f,p.z));
                Color c0=Color.Lerp(new Color(.54f,.30f,.15f),new Color(.14f,.10f,.085f),Mathf.Max(dark*.82f,muzzle*.80f));
                float stripe=(p.z>1.10f&&p.y>1.66f)?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.017f,.042f,Mathf.Abs(p.x))):0;
                c0=Color.Lerp(c0,new Color(.80f,.76f,.65f),stripe*.86f);c0.a=0;colors.Add(c0);
                float chest=Mathf.Exp(-Mathf.Pow((p.z-.12f)/.73f,2)-Mathf.Pow((p.y-1.23f)/.42f,2));breathe.Add(new Vector3(p.x*.035f,(p.y-1.23f)*.012f,0)*chest);
            }
            var t=new List<int>();void Quad(int a,int b,int c,int d,bool flip){if(a<0||b<0||c<0||d<0)return;if(flip){t.Add(a);t.Add(c);t.Add(b);t.Add(a);t.Add(d);t.Add(c);}else{t.Add(a);t.Add(b);t.Add(c);t.Add(a);t.Add(c);t.Add(d);}}
            for(int z=1;z<nz-1;z++)for(int y=1;y<ny-1;y++)for(int x=1;x<nx-1;x++){
                float a=field[Grid(x,y,z)];bool inside=a<0;
                if(inside!=(field[Grid(x+1,y,z)]<0))Quad(cell[Cell(x,y-1,z-1)],cell[Cell(x,y,z-1)],cell[Cell(x,y,z)],cell[Cell(x,y-1,z)],!inside);
                if(inside!=(field[Grid(x,y+1,z)]<0))Quad(cell[Cell(x-1,y,z-1)],cell[Cell(x-1,y,z)],cell[Cell(x,y,z)],cell[Cell(x,y,z-1)],!inside);
                if(inside!=(field[Grid(x,y,z+1)]<0))Quad(cell[Cell(x-1,y-1,z)],cell[Cell(x,y-1,z)],cell[Cell(x,y,z)],cell[Cell(x-1,y,z)],!inside);
            }
            // Confirm orientation against the signed field, rather than relying on a winding convention.
            for(int i=0;i<t.Count;i+=3){Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]],n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<1e-12f)continue;Vector3 m=(a+b+c)/3,offset=n.normalized*.002f;if(Field(m+offset,forms)<Field(m-offset,forms)){int tmp=t[i+1];t[i+1]=t[i+2];t[i+2]=tmp;}}
            var mesh=new Mesh{name="Bay horse connected coat V2",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.boneWeights=weights.ToArray();
            mesh.bindposes=new[]{Matrix4x4.identity,Matrix4x4.Translate(-NeckPivot),Matrix4x4.Translate(-HeadPivot)};
            mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.AddBlendShapeFrame("Breathing",100,breathe.ToArray(),null,null);return mesh;
        }
        Transform Pivot(string name,Transform parent,Vector3 p){var g=new GameObject(name).transform;g.SetParent(parent,false);g.localPosition=p;return g;}
        GameObject Piece(Transform p,PrimitiveType type,string name,Vector3 pos,Vector3 scale,Material m,Quaternion q)=>CampaignWorld.Visual(p,type,name,pos,scale,m,q);
        void Rod(Transform p,string name,Vector3 a,Vector3 b,float width,Material m){Vector3 d=b-a;Piece(p,PrimitiveType.Cylinder,name,(a+b)*.5f,new Vector3(width,d.magnitude*.5f,width),m,Quaternion.FromToRotation(Vector3.up,d));}
        public void Build(Material coat,Material leather,Material dark,Material iron,Material brass,Material cloth,Material ivory){
            var approved=gameObject.AddComponent<CampaignApprovedHorse>();
            if(approved.Build(coat,leather,dark,iron)){enabled=false;return;}
            Destroy(approved); // Editor-only fallback when the approved archive has not yet been imported.
            if(!sharedCoat){sharedCoat=Resources.Load<Mesh>("WesternMaterials/HorseCoatV2");if(!sharedCoat)sharedCoat=CreateCoatMesh();}
            neck=Pivot("Neck articulation",transform,NeckPivot);head=Pivot("Poll articulation",neck,HeadPivot-NeckPivot);neckRest=neck.localRotation;headRest=head.localRotation;
            skin=gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=sharedCoat;skin.sharedMaterial=coat;skin.bones=new[]{transform,neck,head};skin.rootBone=transform;skin.localBounds=new Bounds(new Vector3(0,1.05f,.2f),new Vector3(1.5f,2.8f,3.8f));skin.updateWhenOffscreen=false;
            phase=Mathf.Abs(transform.position.x*1.7f+transform.position.z*.8f);
            Material hair=dark;
            for(int i=0;i<2;i++){
                float s=i==0?-1:1;
                ears[i]=Pivot("Mobile ear",head,new Vector3(s*.105f,.155f,-.04f));
                Piece(ears[i],PrimitiveType.Sphere,"Tapered ear",new Vector3(0,.09f,0),new Vector3(.087f,.25f,.078f),leather,Quaternion.Euler(0,0,-s*12));
                Piece(ears[i],PrimitiveType.Sphere,"Ear inner",new Vector3(0,.09f,.029f),new Vector3(.052f,.15f,.024f),dark,Quaternion.identity);
                eyes[i]=Pivot("Eye",head,new Vector3(s*.153f,.001f,.09f));
                Piece(eyes[i],PrimitiveType.Sphere,"Dark eye",Vector3.zero,new Vector3(.038f,.062f,.075f),iron,Quaternion.identity);
                Piece(eyes[i],PrimitiveType.Sphere,"Catchlight",new Vector3(s*.018f,.014f,.014f),Vector3.one*.011f,ivory,Quaternion.identity);
                Piece(head,PrimitiveType.Sphere,"Nostril",new Vector3(s*.118f,-.348f,.415f),new Vector3(.027f,.060f,.088f),dark,Quaternion.Euler(20,0,0));
                Vector3 a=new Vector3(s*.15f,.09f,.035f),b=new Vector3(s*.155f,-.29f,.34f);
                Rod(head,"Bridle cheek leather",a,b,.028f,leather);
                Piece(head,PrimitiveType.Sphere,"Bit ring",b,new Vector3(.045f,.065f,.065f),brass,Quaternion.identity);
                Rod(head,"Nose band half",b,new Vector3(0,-.275f,.405f),.040f,leather);
                for(int j=0;j<2;j++){float z=j==0?.62f:-.75f;Piece(transform,PrimitiveType.Cylinder,"Shod hoof",new Vector3(s*.215f,.075f,z),new Vector3(.155f,.07f,.205f),iron,Quaternion.Euler(7,0,0));}
                Piece(transform,PrimitiveType.Sphere,"Saddle flap",new Vector3(s*.29f,1.45f,-.15f),new Vector3(.10f,.40f,.55f),leather,Quaternion.identity);
                Rod(transform,"Stirrup leather",new Vector3(s*.34f,1.47f,-.04f),new Vector3(s*.38f,1.01f,-.04f),.037f,leather);
                Vector3 u=new Vector3(s*.39f,.98f,-.04f);
                Rod(transform,"Stirrup outer",u+Vector3.forward*.07f,u-Vector3.up*.13f+Vector3.forward*.07f,.024f,iron);Rod(transform,"Stirrup base",u-Vector3.up*.13f+Vector3.forward*.07f,u-Vector3.up*.13f-Vector3.forward*.07f,.024f,iron);Rod(transform,"Stirrup inner",u-Vector3.up*.13f-Vector3.forward*.07f,u-Vector3.forward*.07f,.024f,iron);
            }
            for(int j=0;j<8;j++){float t=j/7f;Piece(neck,PrimitiveType.Sphere,"Overlapping mane lock",new Vector3(.08f,.09f+t*.50f,-.13f+t*.30f),new Vector3(.15f,.25f,.17f),hair,Quaternion.Euler(24,0,-18));}
            tail=Pivot("Tail swing",transform,new Vector3(0,1.40f,-.99f));
            Rod(tail,"Tail dock",Vector3.zero,new Vector3(0,-.26f,-.14f),.10f,hair);
            for(int i=0;i<4;i++)Piece(tail,PrimitiveType.Sphere,"Tail hair section",new Vector3(0,-.27f-i*.145f,-.15f-i*.035f),new Vector3(.15f-i*.019f,.31f,.14f-i*.013f),hair,Quaternion.Euler(12,0,0));
            Piece(transform,PrimitiveType.Sphere,"Saddle blanket",new Vector3(0,1.53f,-.12f),new Vector3(.73f,.15f,.72f),cloth,Quaternion.identity);
            Piece(transform,PrimitiveType.Sphere,"Leather saddle tree",new Vector3(0,1.62f,-.12f),new Vector3(.53f,.21f,.63f),leather,Quaternion.identity);
            Piece(transform,PrimitiveType.Sphere,"Raised cantle",new Vector3(0,1.72f,-.35f),new Vector3(.50f,.20f,.15f),leather,Quaternion.identity);
            Piece(transform,PrimitiveType.Cylinder,"Pommel",new Vector3(0,1.78f,.14f),new Vector3(.13f,.095f,.13f),leather,Quaternion.identity);
            var collider=gameObject.AddComponent<BoxCollider>();collider.center=new Vector3(0,.95f,0);collider.size=new Vector3(.70f,1.80f,1.92f);
            var nc=neck.gameObject.AddComponent<BoxCollider>();nc.center=new Vector3(0,.20f,.36f);nc.size=new Vector3(.42f,.60f,.58f);
            var hc=head.gameObject.AddComponent<BoxCollider>();hc.center=new Vector3(0,-.15f,.20f);hc.size=new Vector3(.31f,.44f,.55f);
        }
        void LateUpdate(){
            if(!skin)return;if(!viewer)viewer=Camera.main;elapsed+=Time.deltaTime;
            if(viewer&&(viewer.transform.position-transform.position).sqrMagnitude>225&&elapsed<.12f)return;elapsed=0;
            float t=Time.time+phase;float graze=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.94f,Mathf.Sin(t*.13f)));
            float near=viewer?Mathf.Clamp01(1-(viewer.transform.position-transform.position).magnitude/3):0;
            neck.localRotation=neckRest*Quaternion.Euler(34*graze+Mathf.Sin(t*.70f)*2,Mathf.Sin(t*.38f)*5*(1-graze),0);
            head.localRotation=headRest*Quaternion.Euler(16*graze+Mathf.Sin(t*.91f)*3,Mathf.Sin(t*.42f)*7+near*4,0);
            skin.SetBlendShapeWeight(0,50+35*Mathf.Sin(t*1.8f));
            tail.localRotation=Quaternion.Euler(Mathf.Sin(t*.84f)*4,Mathf.Sin(t*1.4f)*16,Mathf.Sin(t*.61f)*7);
            for(int i=0;i<2;i++){ears[i].localRotation=Quaternion.Euler(Mathf.Sin(t*1.3f+i)*11,Mathf.Sin(t*.7f+i*2)*22,0);float blink=1-.90f*Mathf.Pow(Mathf.Max(0,Mathf.Cos(t*1.5f+i*.12f)),70);eyes[i].localScale=new Vector3(1,blink,1);}
        }
    }
}
