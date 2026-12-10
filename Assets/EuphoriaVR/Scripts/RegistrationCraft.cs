using UnityEngine;

namespace EuphoriaVR {
    // Registration-only modeled profiles. Visual meshes never double as dynamic collision meshes.
    // All generated mesh/material/audio resources are owned by their prop and released with the scene.
    public sealed class RegistrationCraft : MonoBehaviour {
        readonly System.Collections.Generic.List<Mesh> meshes=new();
        readonly System.Collections.Generic.List<Material> materials=new();
        AudioSource contact;AudioClip click;float lastContact;
        public static RegistrationCraft At(Transform root){var c=root.GetComponent<RegistrationCraft>();return c?c:root.gameObject.AddComponent<RegistrationCraft>();}
        public Material Tint(Material source,string label,Color tint,float metal=0){
            var m=new Material(source){name=label,color=tint};
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
            if(m.HasProperty("_Reflection"))m.SetFloat("_Reflection",metal*.65f+.06f);
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",metal>.5f?.55f:.12f);
            if(m.HasProperty("_ContactAO"))m.SetFloat("_ContactAO",0);
            materials.Add(m);return m;
        }
        void Add(Transform parent,string label,Vector3 pos,Quaternion rot,Material mat,Vector3[] vertices,Vector2[] uv,int[] tris){
            var mesh=new Mesh{name=label};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=tris;mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var g=new GameObject("Craft detail / "+label);g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localRotation=rot;
            g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        }
        // An axial cross section: radius, height. Closed profiles give real wall thickness and bevels.
        public void Turn(Transform parent,string name,Vector3 pos,Quaternion rot,Material m,int sides,params Vector2[] profile){
            int stride=sides+1;var v=new Vector3[profile.Length*stride];var uv=new Vector2[v.Length];var tri=new int[(profile.Length-1)*sides*6];int k=0;
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=sides;i++){
                float a=2*Mathf.PI*i/sides;int n=j*stride+i;v[n]=new Vector3(Mathf.Cos(a)*profile[j].x,profile[j].y,Mathf.Sin(a)*profile[j].x);uv[n]=new Vector2(i/(float)sides,j/(float)(profile.Length-1));
                if(j<profile.Length-1&&i<sides){tri[k++]=n;tri[k++]=n+stride;tri[k++]=n+stride+1;tri[k++]=n;tri[k++]=n+stride+1;tri[k++]=n+1;}
            }
            Add(parent,name,pos,rot,m,v,uv,tri);
        }
        static Vector2 P(float radius,float height)=>new Vector2(radius,height);
        public void Disk(Transform parent,string name,Vector3 at,Quaternion q,Material m,float r,float h,int sides=64){
            float b=Mathf.Min(h*.28f,r*.10f);
            Turn(parent,name,at,q,m,sides,P(0,-h/2),P(r-b,-h/2),P(r,-h/2+b),P(r,h/2-b),P(r-b,h/2),P(0,h/2));
        }
        public void Ring(Transform parent,string name,Vector3 at,Quaternion q,Material m,float r,float tube,int sides=64){
            var profile=new Vector2[9];for(int i=0;i<=8;i++){float a=Mathf.PI*2*i/8;profile[i]=P(r+tube*Mathf.Cos(a),tube*Mathf.Sin(a));}
            Turn(parent,name,at,q,m,sides,profile);
        }
        public void Box(Transform parent,string label,Vector3 pos,Quaternion rot,Material m,Vector3 size,float bevel){
            float x=size.x*.5f,z=size.z*.5f,y=size.y*.5f;float b=Mathf.Clamp(bevel,.00005f,Mathf.Min(x,Mathf.Min(y,z))*.48f);
            // Four rounded corners, five samples per corner, plus a UV seam.
            const int n=20, stride=n+1;float[] heights={-y,-y+b,y-b,y};float[] insets={b,0,0,b};
            var v=new Vector3[4*stride+2];var uv=new Vector2[v.Length];var t=new int[3*n*6+2*n*3];int k=0;
            for(int j=0;j<4;j++)for(int i=0;i<=n;i++){int a=i%n,corner=a/5;float angle=(corner*90+(a%5)*22.5f)*Mathf.Deg2Rad;float xx=x-insets[j],zz=z-insets[j];float rr=Mathf.Min(b,Mathf.Min(xx,zz)*.8f);
                int id=j*stride+i;float sx=corner==0||corner==3?1:-1,sz=corner<2?1:-1;
                v[id]=new Vector3(sx*(xx-rr)+Mathf.Cos(angle)*rr,heights[j],sz*(zz-rr)+Mathf.Sin(angle)*rr);uv[id]=new Vector2(i/(float)n,j/3f);
                if(j<3&&i<n){t[k++]=id;t[k++]=id+stride;t[k++]=id+stride+1;t[k++]=id;t[k++]=id+stride+1;t[k++]=id+1;}}
            int lo=4*stride,hi=lo+1;v[lo]=Vector3.down*y;v[hi]=Vector3.up*y;uv[lo]=uv[hi]=new Vector2(.5f,.5f);
            for(int i=0;i<n;i++){t[k++]=lo;t[k++]=i;t[k++]=i+1;t[k++]=hi;t[k++]=3*stride+i+1;t[k++]=3*stride+i;}
            Add(parent,label,pos,rot,m,v,uv,t);
        }
        // A single raised relief mesh per face, rather than a TextMesh or dozens of tiny draw calls.
        public void Relief(Transform parent,string name,Material m,float y,System.Collections.Generic.List<Vector4> lines,float width,float depth){
            var v=new System.Collections.Generic.List<Vector3>();var uv=new System.Collections.Generic.List<Vector2>();var t=new System.Collections.Generic.List<int>();
            foreach(var line in lines){Vector2 a=new Vector2(line.x,line.y),b=new Vector2(line.z,line.w),d=b-a;if(d.sqrMagnitude<1e-10f)continue;Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;int o=v.Count;
                Vector2[] p={a+n,a-n,b-n,b+n};for(int j=0;j<2;j++)for(int i=0;i<4;i++){v.Add(new Vector3(p[i].x,y+j*depth,p[i].y));uv.Add(new Vector2(i%2,j));}
                int[] idx={4,6,5,4,7,6,0,1,2,0,2,3,0,5,1,0,4,5,1,6,2,1,5,6,2,7,3,2,6,7,3,4,0,3,7,4};foreach(int i in idx)t.Add(o+i);
            }
            if(v.Count>0)Add(parent,name,Vector3.zero,Quaternion.identity,m,v.ToArray(),uv.ToArray(),t.ToArray());
        }
        static void Segment(System.Collections.Generic.List<Vector4> l,float ax,float az,float bx,float bz)=>l.Add(new Vector4(ax,az,bx,bz));
        static readonly string[] Digits={"abcdef","bc","abged","abgcd","fgbc","afgcd","afgecd","abc","abcdefg","abfgcd"};
        static void Number(System.Collections.Generic.List<Vector4> l,string number,float x,float z,float w,float h){
            Vector4[] segments={new Vector4(0,1,1,1),new Vector4(1,1,1,.5f),new Vector4(1,.5f,1,0),new Vector4(1,0,0,0),new Vector4(0,0,0,.5f),new Vector4(0,.5f,0,1),new Vector4(0,.5f,1,.5f)};
            foreach(char c in number){string set=c>='0'&&c<='9'?Digits[c-'0']:c=='B'?"fegcd":c=='-'?"g":"";
                foreach(char a in set){var s=segments[a-'a'];Segment(l,x+s.x*w,z+s.y*h,x+s.z*w,z+s.w*h);}x+=w*1.43f;}
        }
        public void PencilModel(Transform p,Material wood,Material graphite){
            var lacquer=Tint(wood,"Honey cedar lacquer",new Color(.72f,.37f,.12f));var cedar=Tint(wood,"Exposed pale cedar",new Color(.93f,.73f,.44f));var stamp=Tint(graphite,"Pencil gilt stamp",new Color(.68f,.45f,.20f),.25f);
            var q=Quaternion.Euler(90,0,0); // +Y maps to +Z, exact tip at +.080m.
            Turn(p,"Six-sided cedar shaft",Vector3.zero,q,lacquer,6,P(0,-.079f),P(.0045f,-.079f),P(.0051f,-.077f),P(.0051f,.049f),P(.0048f,.052f),P(0,.052f));
            Turn(p,"Sharpened cedar",Vector3.zero,q,cedar,12,P(.0048f,.050f),P(.0042f,.058f),P(.0024f,.068f),P(.00145f,.073f),P(0,.073f));
            Turn(p,"Exposed graphite",Vector3.zero,q,graphite,16,P(.00165f,.069f),P(.00140f,.073f),P(.00025f,.080f),P(0,.080f));
            Ring(p,"Rear dark ink band",Vector3.back*.073f,q,graphite,.0047f,.00035f,12);
            var label=CampaignWorld.Text(p,"CEDAR  •  No. 2",new Vector3(0,.0045f,-.018f),.000105f,stamp.color,Quaternion.Euler(90,0,90));label.fontStyle=FontStyle.Bold;
        }
        public void MedalModel(Transform p,Material gold,Material dark,Material cloth){
            var rim=Tint(gold,"Burnished gold rim",new Color(.90f,.62f,.23f),.86f);
            var field=Tint(gold,"Antique gold field",new Color(.62f,.38f,.12f),.70f);
            var bright=Tint(gold,"Polished raised gold",new Color(1f,.79f,.39f),.90f);
            Vector3 center=Vector3.forward*.018f;
            Disk(p,"Beveled die-struck medal",center,Quaternion.identity,rim,.039f,.012f,96);
            foreach(int side in new[]{-1,1}){
                float sign=side;var q=side>0?Quaternion.identity:Quaternion.Euler(180,0,0);
                var face=new GameObject(side>0?"Obverse die":"Reverse die").transform;face.SetParent(p,false);face.localPosition=center;face.localRotation=q;
                Disk(face,"Recessed patinated field",Vector3.up*.0061f,Quaternion.identity,field,.032f,.0014f);
                Ring(face,"Ink border",Vector3.up*.0069f,Quaternion.identity,dark,.0345f,.0011f,96);
                Ring(face,"Polished outer bead",Vector3.up*.0068f,Quaternion.identity,bright,.0366f,.00065f,96);
                Ring(face,"Inner engraved ring",Vector3.up*.0070f,Quaternion.identity,rim,.026f,.00055f);
                var strokes=new System.Collections.Generic.List<Vector4>();
                for(int i=0;i<24;i++){float a=i*Mathf.PI/12;float x=Mathf.Cos(a),z=Mathf.Sin(a);Segment(strokes,x*.029f,z*.029f,x*.0316f,z*.0316f);}
                if(side>0){
                    // Original winged steel-ball motif; mirrored feathers surround a central orb.
                    for(int i=0;i<28;i++){float a=i*Mathf.PI*2/28,b=(i+1)*Mathf.PI*2/28;Segment(strokes,.008f*Mathf.Cos(a),.007f+.008f*Mathf.Sin(a),.008f*Mathf.Cos(b),.007f+.008f*Mathf.Sin(b));}
                    foreach(int s in new[]{-1,1})for(int i=0;i<4;i++){float z=.010f-i*.0032f;Segment(strokes,s*.008f,z,s*(.022f-i*.002f),z+.006f);Segment(strokes,s*(.022f-i*.002f),z+.006f,s*.012f,z-.003f);}
                    Number(strokes,"B-637",-.019f,-.019f,.0053f,.008f);
                }else{
                    // Compass rose on reverse, registration year below.
                    for(int i=0;i<8;i++){float a=i*Mathf.PI/4,b=a+.22f;float r=i%2==0?.020f:.013f;Segment(strokes,Mathf.Cos(a)*r,.006f+Mathf.Sin(a)*r,Mathf.Cos(b)*.005f,.006f+Mathf.Sin(b)*.005f);Segment(strokes,Mathf.Cos(a)*r,.006f+Mathf.Sin(a)*r,Mathf.Cos(a-.22f)*.005f,.006f+Mathf.Sin(a-.22f)*.005f);}
                    Number(strokes,"1890",-.015f,-.023f,.0054f,.008f);
                }
                Relief(face,"Dark engraved relief keyline",dark,.0072f,strokes,.00135f,.00055f);
                Relief(face,"Raised polished die lettering and emblem",bright,.00775f,strokes,.00076f,.00072f);
            }
            // One mesh, 96 actual raised edge reeds (no extra GameObjects or texture decals).
            const int count=384;var edgeV=new Vector3[(count+1)*2];var edgeUV=new Vector2[edgeV.Length];var edgeT=new int[count*6];int k=0;
            for(int i=0;i<=count;i++){float a=i*Mathf.PI*2/count;float r=i%4==0||i%4==3?.03915f:.03965f;for(int j=0;j<2;j++){int id=i*2+j;edgeV[id]=new Vector3(Mathf.Cos(a)*r,j==0?-.0025f:.0025f,Mathf.Sin(a)*r);edgeUV[id]=new Vector2(i/(float)count,j);}if(i<count){int o=i*2;edgeT[k++]=o;edgeT[k++]=o+1;edgeT[k++]=o+3;edgeT[k++]=o;edgeT[k++]=o+3;edgeT[k++]=o+2;}}
            Add(p,"Ninety-six dimensional edge reeds",center,Quaternion.identity,field,edgeV,edgeUV,edgeT);
            Ring(p,"Ribbon eye",new Vector3(0,0,-.024f),Quaternion.identity,rim,.009f,.0021f,32);
            Box(p,"Folded indigo grosgrain ribbon",new Vector3(0,0,-.046f),Quaternion.identity,cloth,new Vector3(.039f,.005f,.038f),.002f);
            foreach(int s in new[]{-1,1})Box(p,"Woven gold ribbon stripe",new Vector3(s*.013f,.003f,-.046f),Quaternion.identity,bright,new Vector3(.0025f,.001f,.035f),.0003f);
            SetupSound(true);
        }
        public void CupModel(Transform p,Material wood,Material metal,Material dark){
            var bronze=Tint(metal,"Aged engraved bronze",new Color(.64f,.40f,.19f),.67f);
            var gilt=Tint(metal,"Polished cup binding",new Color(.88f,.65f,.30f),.81f);
            Turn(p,"Hollow spun brass cup",Vector3.zero,Quaternion.identity,bronze,64,P(0,0),P(.043f,0),P(.048f,.004f),P(.047f,.011f),P(.043f,.017f),P(.044f,.087f),P(.047f,.093f),P(.047f,.099f),P(.040f,.100f),P(.038f,.094f),P(.038f,.012f),P(0,.012f));
            Ring(p,"Rolled lip",Vector3.up*.096f,Quaternion.identity,gilt,.044f,.0028f);
            Ring(p,"Dark upper engraving",Vector3.up*.082f,Quaternion.identity,dark,.044f,.0008f);
            Ring(p,"Lower rolled foot",Vector3.up*.009f,Quaternion.identity,gilt,.046f,.0017f);
            Ring(p,"Lower engraved band",Vector3.up*.025f,Quaternion.identity,dark,.044f,.0009f);
            for(int i=0;i<12;i++){float a=i*30f;Vector3 radial=Quaternion.Euler(0,a,0)*Vector3.forward;Box(p,"Embossed fluted brass rib",radial*.0436f+Vector3.up*.053f,Quaternion.Euler(0,a,0),gilt,new Vector3(.003f,.046f,.0018f),.0007f);}
            var baseCol=p.gameObject.AddComponent<BoxCollider>();baseCol.center=Vector3.up*.006f;baseCol.size=new Vector3(.073f,.012f,.073f);
            for(int i=0;i<12;i++){float a=i*30;var g=new GameObject("Cup wall collision");g.transform.SetParent(p,false);g.transform.localRotation=Quaternion.Euler(0,a,0);g.transform.localPosition=g.transform.localRotation*new Vector3(0,.054f,.043f);var c=g.AddComponent<BoxCollider>();c.size=new Vector3(.0225f,.086f,.008f);}
        }
        public void SetupSound(bool metal){
            if(contact)return;contact=gameObject.AddComponent<AudioSource>();contact.playOnAwake=false;contact.spatialBlend=1;contact.minDistance=.12f;contact.maxDistance=2.8f;
            const int rate=22050;int n=metal?3000:1800;var samples=new float[n];uint seed=1837;
            for(int i=0;i<n;i++){float t=i/(float)rate;seed=1664525u*seed+1013904223u;float noise=((seed>>8)/16777215f)*2-1;float f=metal?1850:340;samples[i]=(Mathf.Sin(t*f*6.28318f)*.26f+Mathf.Sin(t*f*1.63f*6.28318f)*.12f+noise*.13f)*Mathf.Exp(-t*(metal?42:70));}
            click=AudioClip.Create(metal?"Handcrafted brass contact":"Cedar contact",n,1,rate,false);click.SetData(samples,0);
        }
        public void Tap(float volume=.20f){if(!contact||!click||Time.unscaledTime-lastContact<.10f)return;lastContact=Time.unscaledTime;contact.PlayOneShot(click,Mathf.Clamp01(volume));}
        void OnCollisionEnter(Collision c){if(c.relativeVelocity.magnitude>.12f)Tap(Mathf.Clamp(c.relativeVelocity.magnitude*.14f,.04f,.42f));}
        void OnDestroy(){foreach(var m in meshes)if(m)Destroy(m);foreach(var m in materials)if(m)Destroy(m);if(click)Destroy(click);}
    }

}
