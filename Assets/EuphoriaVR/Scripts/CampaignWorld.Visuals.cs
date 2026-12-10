using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EuphoriaVR {
    public sealed partial class CampaignWorld {
        // Map-exclusive texture profiles. The shared WesternMaterials and cast atlas are untouched.
        public const int MapTextureCount=13;
        public static int MapTextureSize(int kind)=>kind==1||kind==2||kind==3||(kind>=8&&kind<=10)?1024:512;
        public static (Texture2D albedo,Texture2D detail) GenerateMapTextures(int kind,bool readable,int resolution){
            int n=Mathf.Clamp(resolution,256,1024),count=n*n;
            var pixels=new Color32[count];var relief=new float[count];var packed=new Color32[count];var rough=new float[count];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x/(float)n,v=y/(float)n;
                float broad=PeriodicNoise(u,v,4,kind*147),medium=PeriodicNoise(u,v,16,kind*83),grain=PeriodicNoise(u,v,64,kind*31),fine=PeriodicNoise(u,v,128,kind*59);
                float tone=.78f+(broad-.5f)*.16f+(grain-.5f)*.10f,height=.50f,r=.84f;
                Color hue=Color.white;
                switch(kind){
                    case 1:case 2: {
                        float board=u*5f,local=Mathf.Repeat(board,1),seam=Mathf.Min(local,1-local);
                        float warp=Mathf.Sin(v*Mathf.PI*2)*.015f+Mathf.Sin(v*Mathf.PI*6)*.006f;
                        float lines=Mathf.Sin((u+warp+(medium-.5f)*.013f)*Mathf.PI*2*48f);
                        float seamShade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.049f,seam));
                        float boardTone=PeriodicNoise((Mathf.Floor(board)+.5f)/5f,.5f,5,713);
                        tone=.80f+lines*.055f+(boardTone-.5f)*.24f+(grain-.5f)*.13f-seamShade*.30f;
                        height=.53f+lines*.062f-seamShade*.34f+(medium-.5f)*.04f;
                        for(int k=0;k<2;k++){
                            float ku=k==0?.27f:.73f,kv=k==0?.33f:.78f;
                            float du=Mathf.Abs(u-ku),dv=Mathf.Abs(v-kv);du=Mathf.Min(du,1-du);dv=Mathf.Min(dv,1-dv);
                            float dist=Mathf.Sqrt(du*du*12+dv*dv*.65f);
                            float knot=Mathf.Exp(-dist*18),rings=Mathf.Sin(dist*148)*knot;
                            tone+=rings*.09f-knot*.17f;height+=rings*.055f;
                        }
                        if(kind==2){
                            float flake=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.67f,.83f,medium*.64f+grain*.36f));
                            float peel=flake*(.4f+.6f*seamShade);
                            tone=Mathf.Lerp(.88f+(broad-.5f)*.14f-seamShade*.21f,tone*.70f,peel);
                            height=Mathf.Lerp(.55f-seamShade*.25f,height,peel);hue=new Color(1,.98f,.94f);r=.78f;
                        }else{hue=new Color(1,.96f,.90f);r=.76f;}
                        break;
                    }
                    case 3: {
                        // Even row count across the tile keeps the staggered bond seamless.
                        float row=v*8,by=Mathf.Repeat(row,1),bx=Mathf.Repeat(u*4+Mathf.Floor(row)*.5f,1);
                        float edge=Mathf.Min(Mathf.Min(bx,1-bx),Mathf.Min(by,1-by))+(grain-.5f)*.036f;
                        float brick=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.078f,edge));
                        float block=PeriodicNoise((Mathf.Floor(u*4+Mathf.Floor(row)*.5f)+.5f)/4f,(Mathf.Floor(row)+.5f)/8f,4,317);
                        tone=Mathf.Lerp(.49f+(grain-.5f)*.10f,.76f+(block-.5f)*.23f+(medium-.5f)*.12f+(fine-.5f)*.10f,brick);
                        height=Mathf.Lerp(.17f,.58f+(grain-.5f)*.13f,brick);
                        hue=Color.Lerp(new Color(.92f,.88f,.80f),new Color(1,.94f,.86f),brick);r=.88f;break;
                    }
                    case 4: {
                        float cellX=u*5,cellY=v*4,nearest=10,second=10,stoneTone=.5f;
                        int ix=Mathf.FloorToInt(cellX),iy=Mathf.FloorToInt(cellY);
                        for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                            int cx=ix+i,cy=iy+j;float sx=(cx%5+5)%5/5f,sy=(cy%4+4)%4/4f;
                            float px=cx+.20f+PeriodicNoise(sx,sy,8,131)*.60f,py=cy+.20f+PeriodicNoise(sx,sy,8,293)*.60f;
                            float d=(cellX-px)*(cellX-px)+(cellY-py)*(cellY-py);
                            if(d<nearest){second=nearest;nearest=d;stoneTone=PeriodicNoise(sx,sy,8,813);}else if(d<second)second=d;
                        }
                        float edge=second-nearest+(grain-.5f)*.10f;
                        float block=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.16f,edge));
                        tone=Mathf.Lerp(.42f+(grain-.5f)*.07f,.72f+(stoneTone-.5f)*.24f+(grain-.5f)*.14f,block);
                        height=Mathf.Lerp(.19f,.56f+(fine-.5f)*.12f,block);hue=new Color(1,.98f,.92f);r=.92f;break;
                    }
                    case 5: {
                        float oxide=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.80f,medium*.65f+grain*.35f));
                        float scratches=Mathf.Pow(Mathf.Abs(Mathf.Sin((u+Mathf.Sin(v*Mathf.PI*2)*.018f)*Mathf.PI*2*74f)),18)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.87f,broad));
                        tone=.76f-oxide*.27f+scratches*.12f+(fine-.5f)*.12f;height=.50f+(fine-.5f)*.08f-scratches*.03f;r=.43f+oxide*.36f;hue=Color.Lerp(Color.white,new Color(1,.81f,.63f),oxide*.50f);break;
                    }
                    case 6: {
                        float row=v*8,by=Mathf.Repeat(row,1),bx=Mathf.Repeat(u*5+Mathf.Floor(row)*.5f,1);
                        float seam=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.015f,.065f,Mathf.Min(bx,1-bx)));
                        float lap=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.13f,by));
                        tone=.79f+(medium-.5f)*.16f+(fine-.5f)*.09f-seam*.23f-lap*.27f;
                        height=.55f+by*.14f-seam*.21f-lap*.29f;r=.86f;hue=new Color(1,.95f,.87f);break;
                    }
                    case 7: {
                        float thread=Mathf.Sin(u*Mathf.PI*2*80)*Mathf.Sin(v*Mathf.PI*2*80);
                        float stain=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.84f,medium));
                        tone=.86f+thread*.054f+(broad-.5f)*.12f-stain*.13f;
                        height=.51f+thread*.039f+(grain-.5f)*.026f;r=.90f;hue=new Color(1,.98f,.91f);break;
                    }
                    case 11:case 13: {
                        // Single masonry face, with no printed mortar on actual 3D blocks.
                        float pit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.73f,.92f,fine));
                        float mottled=PeriodicNoise(u,v,12,kind*37);
                        tone=.80f+(broad-.5f)*.19f+(mottled-.5f)*.13f+(grain-.5f)*.12f-pit*.16f;
                        height=.54f+(grain-.5f)*.14f-pit*.15f;r=kind==13?.91f:.83f;
                        hue=kind==13?new Color(1,.98f,.94f):new Color(1,.95f,.90f);break;
                    }
                    case 12: {
                        // Single timber surface. Real geometry provides board joints.
                        float warped=u+Mathf.Sin(v*Mathf.PI*2)*.018f+(medium-.5f)*.007f;
                        float grainLine=Mathf.Sin(warped*Mathf.PI*2*42);
                        float abrasion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.88f,medium));
                        tone=.82f+grainLine*.075f+(broad-.5f)*.14f+(grain-.5f)*.08f-abrasion*.10f;
                        height=.52f+grainLine*.065f+(fine-.5f)*.055f;r=.79f;hue=new Color(1,.97f,.92f);break;
                    }
                    default: {
                        // Weathered earth: wind-shaped patches and uneven grit at multiple scales.
                        float gravel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.86f,grain));
                        float grit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.91f,fine));
                        float drift=PeriodicNoise(u,v,6,kind*87),pockets=PeriodicNoise(u,v,24,kind*13);
                        float crust=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.84f,medium));
                        float crackField=Mathf.Sin((u*9f+v*7f)*Mathf.PI*2+(pockets-.5f)*1.8f);
                        float cracks=crust*Mathf.Pow(1-Mathf.Abs(crackField),14)*(kind==10?1f:.34f);
                        float compact=kind==9?.72f:kind==10?.38f:0;
                        tone=.78f+(broad-.5f)*.24f+(drift-.5f)*.15f+(medium-.5f)*.13f+gravel*.14f*(1-compact)+grit*.09f-cracks*.18f;
                        height=.46f+gravel*.17f*(1-compact*.7f)+(grain-.5f)*.16f+grit*.11f-cracks*.13f;
                        if(kind==10){tone*=.86f+(medium-.5f)*.12f;r=.69f+grain*.18f;hue=new Color(1,.94f,.82f);}
                        else if(kind==9){r=.91f;hue=new Color(1,.97f,.88f);}
                        else{r=.95f;hue=new Color(1,.985f,.87f);}
                        break;
                    }
                }
                int k0=y*n+x;relief[k0]=Mathf.Clamp01(height);rough[k0]=r;pixels[k0]=new Color(Mathf.Clamp01(tone*hue.r),Mathf.Clamp01(tone*hue.g),Mathf.Clamp01(tone*hue.b),1);
            }
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                int k=y*n+x;float dx=relief[y*n+(x+1)%n]-relief[y*n+(x+n-1)%n],dy=relief[((y+1)%n)*n+x]-relief[((y+n-1)%n)*n+x];
                Vector3 normal=new Vector3(-dx*3.2f,-dy*3.2f,1).normalized;
                packed[k]=new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,Mathf.Clamp01(rough[k]),Mathf.Lerp(.55f,1,Mathf.Clamp01(relief[k]*1.8f)));
            }
            var albedo=new Texture2D(n,n,TextureFormat.RGBA32,true,false){name="Frontier map albedo "+kind,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            albedo.SetPixels32(pixels);albedo.Apply(true,!readable);
            var detail=new Texture2D(n,n,TextureFormat.RGBA32,true,true){name="Frontier map relief "+kind,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
            detail.SetPixels32(packed);detail.Apply(true,!readable);return(albedo,detail);
        }
        readonly Dictionary<int,(Texture2D albedo,Texture2D detail)> mapTextureBank=new();
        readonly Dictionary<(Material,int,bool,bool,int),Material> mapMaterialBank=new();
        (Texture2D albedo,Texture2D detail) MapTextures(int kind){
            if(mapTextureBank.TryGetValue(kind,out var cached))return cached;
            var a=Resources.Load<Texture2D>("FrontierMaterials/Albedo"+kind);var d=Resources.Load<Texture2D>("FrontierMaterials/Detail"+kind);
            if(!a||!d){var generated=GenerateMapTextures(kind,false,256);a=generated.albedo;d=generated.detail;textures.Add(a);textures.Add(d);}
            return mapTextureBank[kind]=(a,d);
        }
        public static int MapMaterialProfile(string materialName){
            if(string.IsNullOrEmpty(materialName))return 0;
            string s=materialName.ToLowerInvariant();
            if(s.StartsWith("approved / "))return 0;
            if(s.Contains("mud")||s.Contains("wheel-polished")||s.Contains("damp service yard"))return 10;
            if(s.Contains("road")||s.Contains("pedestrian"))return 9;
            if(s.Contains("earth")||s.Contains("dirt")||s.Contains("sandstone"))return 8;
            if(s.Contains("roof"))return 6;
            if(s.Contains("stone")||s.Contains("stucco")||s.Contains("plaster"))return 4;
            if(s.Contains("brick")||s.Contains("masonry")||s.Contains("terracotta"))return 3;
            if(s.Contains("paint")||s.Contains("siding")||s.Contains("whitewash")||s.Contains("barn boards")||s.Contains("limewashed"))return 2;
            if(s.Contains("cedar")||s.Contains("walnut")||s.Contains("timber")||s.Contains("tree bark"))return 1;
            if(s.Contains("brass")||s.Contains("indigo ink")||s.Contains("iron"))return 5;
            if(s.Contains("canvas")||s.Contains("cloth")||s.Contains("indigo"))return 7;
            return 0;
        }
        public static bool MapInkEdgeName(string name){
            if(string.IsNullOrEmpty(name))return false;
            return name.Contains("casing")||name.Contains("jamb")||name.Contains("lintel")||name.Contains("mullion")||name.Contains("sill")||
                name.Contains("Door leaf")||name.Contains("Door inset")||name.Contains("Door handle")||name.Contains("Fascia")||
                name.Contains("Signpost")||name.Contains("direction board")||name.Contains("Porch support")||name.Contains("Balcony handrail")||
                name.Contains("counter")||name.Contains("workbench")||name.Contains("Bed headboard")||name.Contains("Bed frame")||name.Contains("Timber bed frame")||
                name.Contains("Garden long edging")||name.Contains("Garden end edging")||name.Contains("Holding-cell bars")||name.Contains("Shelf board")||name.Contains("Stock shelf");
        }
        bool IsMapGroundMaterial(Material m)=>m&&m.shader&&m.shader.name=="Euphoria/CampaignMapGround";
        void ApplyFrontierVisualPass(){
            var surface=Resources.Load<Shader>("CampaignMapSurface");var ground=Resources.Load<Shader>("CampaignMapGround");
            if(!surface||!ground||!surface.isSupported||!ground.isSupported){Debug.LogWarning("Frontier visual shaders unsupported; retaining original environment materials.");return;}
            int count=0,edges=0,props=0;
            var glassShader=Resources.Load<Shader>("CampaignWindowGlass");Material transparentGlass=null;
            if(glassShader&&glassShader.isSupported){transparentGlass=new Material(glassShader){name="Frontier translucent window glazing",color=new Color(.38f,.48f,.45f,.20f)};mats.Add(transparentGlass); }
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>()){
                if(!renderer||!renderer.enabled||renderer.GetComponentInParent<CampaignPencilGrip>()||renderer.GetComponentInParent<CampaignTownMotion>()||renderer.GetComponentInParent<CampaignHorse>()||renderer.GetComponentInParent<EuphoriaRig>()||renderer.GetComponentInParent<EuphoriaSmoothHuman>())continue;
                var source=renderer.sharedMaterial;var filter=renderer.GetComponent<MeshFilter>();
                if(!source||!source.shader||!filter||!filter.sharedMesh||renderer.sharedMaterials.Length!=1)continue;
                if(transparentGlass&&source.name.StartsWith("Frontier / Dark reflected window",StringComparison.Ordinal)){renderer.sharedMaterial=transparentGlass;renderer.shadowCastingMode=ShadowCastingMode.Off;count++;continue;}
                bool isGround=source.shader.name=="Euphoria/CampaignGround";
                if(!isGround&&source.shader.name!="Euphoria/CampaignSurface")continue;
                bool vegetation=source.name.Contains("Coastal scrub")||source.name.Contains("Dry grass")||source.name.Contains("Sunlit coastal scrub");
                bool approved=source.name.StartsWith("Approved / ",StringComparison.Ordinal);
                int kind=MapMaterialProfile(source.name);
                bool craft=renderer.name.StartsWith("Craft detail / ",StringComparison.Ordinal);
                bool edge=!isGround&&(craft?kind!=6:filter.sharedMesh.vertexCount==24||renderer.name=="Lapped siding relief");
                int groundMode=isGround?(vegetation?2:renderer.name.StartsWith("Road / ",StringComparison.Ordinal)?3:renderer.name.StartsWith("Terrain sector ")?0:1):0;
                bool lapped=renderer.name=="Lapped siding relief";
                if(!isGround){if(craft&&(kind==3||kind==4))kind=kind==3?11:13;else if((craft||lapped)&&(kind==1||kind==2||kind==6))kind=12;}
                var key=(source,kind,edge,isGround,craft?3:lapped?4:groundMode);
                if(!mapMaterialBank.TryGetValue(key,out var copy)){
                    copy=new Material(source){name=source.name+" / frontier visual",enableInstancing=true};
                    copy.shader=isGround?ground:surface;
                    if(kind>0){
                        var bank=MapTextures(kind);copy.mainTexture=bank.albedo;copy.mainTextureScale=Vector2.one;
                        if(isGround){
                            copy.SetFloat("_MapGroundKind",Mathf.Max(0,kind-8));
                            if(kind>=8&&kind<=10){copy.SetTexture("_SurfaceDetail",bank.detail);copy.SetFloat("_GroundRelief",kind==8?.83f:kind==9?.52f:.68f);}
                            if(groundMode==3){copy.SetTexture("_GroundBaseTex",MapTextures(8).albedo);copy.SetColor("_GroundBaseColor",Dirt.color);}
                        }
                        else{
                            copy.SetTexture("_SurfaceDetail",bank.detail);copy.SetFloat("_DetailStrength",kind==3||kind==4?.60f:kind==5?.26f:kind==7?.22f:.46f);
                            if(source.GetFloat("_WorldTiling")>.001f)copy.SetFloat("_WorldTiling",kind==1||kind==2?.85f:kind==3?.63f:kind==4?.52f:kind==6?.80f:kind==11||kind==13?1.35f:kind==12?1.1f:1f);
                            if(kind==11||kind==13)copy.SetFloat("_DetailStrength",.55f);
                            if(kind==12)copy.SetFloat("_DetailStrength",.43f);
                        }
                    }
                    if(isGround)copy.SetFloat("_MapGroundInkMode",groundMode);
                    if(!isGround){
                        bool glass=source.name.ToLowerInvariant().Contains("glass")||source.name.ToLowerInvariant().Contains("window");
                        copy.SetFloat("_MapWeather",glass?.12f:approved?.30f:kind==5?.45f:.70f);
                        copy.SetFloat("_MapInk",1f);
                        copy.SetFloat("_MapEdge",edge?(craft?.72f:1f):0);
                        copy.SetFloat("_MapHull",craft?.48f:glass?.70f:1.16f);
                        copy.SetFloat("_MapGrainAxis",lapped?1f:0f);
                    }
                    mats.Add(copy);mapMaterialBank.Add(key,copy);
                }
                renderer.sharedMaterial=copy;if(isGround&&!vegetation)renderer.receiveShadows=true;else if(!isGround)renderer.receiveShadows=true;count++;if(edge)edges++;if(approved)props++;
            }
            BuildMapWeathering();
            Debug.Log("Frontier visual material pass: "+count+" renderers, "+edges+" cube edge accents, "+props+" textured prop parts, "+mapMaterialBank.Count+" shared material variants. Character materials unchanged.");
        }
        readonly Dictionary<Material,Material> fragmentInkMaterials=new();
        internal void ApplyFragmentInk(Renderer renderer){
            if(!renderer||!renderer.sharedMaterial||!FrontierActive)return;
            var original=renderer.sharedMaterial;var shader=Resources.Load<Shader>("CampaignMapSurface");if(!shader||!shader.isSupported)return;
            if(!fragmentInkMaterials.TryGetValue(original,out var ink)){
                ink=new Material(original){shader=shader,name=original.name+" / fragment ink"};ink.SetFloat("_MapInk",1f);ink.SetFloat("_MapHull",.45f);ink.SetFloat("_MapEdge",0f);mats.Add(ink);fragmentInkMaterials.Add(original,ink);
            }renderer.sharedMaterial=ink;
        }
        sealed class MapDecalBatch {public readonly List<Vector3> vertices=new();public readonly List<Vector2> uv=new();public readonly List<Color32> colors=new();public readonly List<int> indices=new();}
        void BuildMapWeathering(){
            var shader=Resources.Load<Shader>("CampaignMapDecal");if(!shader||!shader.isSupported)return;
            var material=new Material(shader){name="Map threshold weathering"};mats.Add(material);
            var groups=new Dictionary<Vector2Int,MapDecalBatch>();var random=new System.Random(1890);
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            Physics.SyncTransforms();
            foreach(var building in Plan.buildings){
                if(!building.open||building.id=="registration")continue;
                Quaternion rotation=Quaternion.Euler(0,building.yaw,0);
                Vector3 origin=FGround(building.x,building.z);
                for(int i=0;i<8;i++){
                    float x=((float)random.NextDouble()-.5f)*1.35f;
                    float z=-building.d*.5f-.15f-(float)random.NextDouble()*.90f;
                    Vector3 center=origin+rotation*new Vector3(x,0,z);
                    float w=.085f+(float)random.NextDouble()*.16f,h=.16f+(float)random.NextDouble()*.24f;
                    Quaternion q=rotation*Quaternion.Euler(0,((float)random.NextDouble()-.5f)*50f,0);
                    var corners=new Vector3[4];bool ok=true;float lo=100,hi=-100;
                    for(int k=0;k<4;k++){
                        Vector3 point=center+q*new Vector3((k&1)==0?-w:w,0,(k&2)==0?-h:h);
                        float baseY=FrontierHeight(point.x,point.z);
                        if(!Physics.Raycast(new Vector3(point.x,baseY+.30f,point.z),Vector3.down,out var hit,.55f,mask,QueryTriggerInteraction.Ignore)||hit.rigidbody||hit.normal.y<.70f||hit.point.y-baseY>.16f){ok=false;break;}
                        corners[k]=hit.point+Vector3.up*.023f;lo=Mathf.Min(lo,hit.point.y);hi=Mathf.Max(hi,hit.point.y);
                    }
                    if(!ok||hi-lo>.045f)continue;
                    var key=new Vector2Int(Mathf.FloorToInt(center.x/12),Mathf.FloorToInt(center.z/12));
                    if(!groups.TryGetValue(key,out var batch)){batch=new MapDecalBatch();groups.Add(key,batch);}
                    int start=batch.vertices.Count;
                    var tint=building.style=="forge"?new Color32(65,48,37,100):new Color32(89,65,43,(byte)(56+random.Next(40)));
                    for(int k=0;k<4;k++){batch.vertices.Add(corners[k]);batch.uv.Add(new Vector2(k&1,(k>>1)&1));batch.colors.Add(tint);}
                    batch.indices.Add(start);batch.indices.Add(start+2);batch.indices.Add(start+1);batch.indices.Add(start+1);batch.indices.Add(start+2);batch.indices.Add(start+3);
                }
            }
            foreach(var pair in groups){
                var batch=pair.Value;var mesh=new Mesh{name="Map threshold wear mesh"};mesh.SetVertices(batch.vertices);mesh.SetUVs(0,batch.uv);mesh.SetColors(batch.colors);mesh.SetTriangles(batch.indices,0);mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var go=new GameObject("Map threshold weathering");go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            }
        }
    }
}
