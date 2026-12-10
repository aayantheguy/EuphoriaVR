using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // One real item, one mount. Extend the slot definitions later; no right-hand object exists in Chapter I.
    [DefaultExecutionOrder(-35)]
    public sealed class CampaignWaistEquipment:MonoBehaviour {
        CampaignChapter chapter;EuphoriaQuestPlayer player;EuphoriaPlayerAvatar avatar;Transform pouch,seat;CampaignPencilGrip stored;
        AudioSource rustleSource;AudioClip rustle;readonly List<Mesh> meshes=new();readonly Collider[] nearby=new Collider[24];
        float size=1;bool ready,storageAnnounced;Vector3 previousPosition;float sway;
        const int SceneMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        public bool Contains(CampaignPencilGrip item)=>item&&stored==item&&item.Stowed&&item.Mount==seat;
        bool Usable=>chapter&&player&&ready&&player.HeadReady&&!player.MenuOpen&&!chapter.IsTransitioning&&Application.isFocused&&(chapter.State==CampaignChapter.Phase.Retrieve||chapter.State==CampaignChapter.Phase.Registered);
        public void Setup(CampaignChapter owner,EuphoriaQuestPlayer tracked,Material leather,Material lining,Material thread){
            chapter=owner;player=tracked;avatar=player.GetComponent<EuphoriaPlayerAvatar>();if(avatar)avatar.WaistUpdated+=AfterAvatarPose;pouch=new GameObject("Open saddle-stitched leather satchel").transform;pouch.SetParent(transform,false);
            seat=new GameObject("Internal left equipment mount").transform;seat.SetParent(transform,false);
            BuildBag(leather,lining,thread);
            rustleSource=gameObject.AddComponent<AudioSource>();rustleSource.playOnAwake=false;rustleSource.spatialBlend=1;rustleSource.dopplerLevel=0;rustleSource.minDistance=.3f;rustleSource.maxDistance=4;
            const int rate=22050;var wave=new float[rate/5];uint seed=651;float low=0;
            for(int i=0;i<wave.Length;i++){seed=1664525u*seed+1013904223u;float v=(seed>>8)/16777215f*2-1;low=Mathf.Lerp(low,v,.13f);float t=i/(float)rate;wave[i]=(low*.68f+v*.15f)*Mathf.Sin(Mathf.PI*i/wave.Length)*(.35f+.65f*Mathf.Abs(Mathf.Sin(t*98)));}
            rustle=AudioClip.Create("Original leather rustle",wave.Length,1,rate,false);rustle.SetData(wave,0);
            RefreshPose();
        }
        public static bool InsertionZone(Vector3 local,float scale)=>Mathf.Abs(local.x)<=.13f*scale&&Mathf.Abs(local.z)<=.13f*scale&&local.y>=-.035f*scale&&local.y<=.22f*scale;
        public void RefreshPose(){
            if(!player||!player.HeadReady||!Application.isFocused||!player.TryWaistPose(out var hip,out var rotation,out var scale)){ready=false;if(pouch)pouch.gameObject.SetActive(false);if(stored)stored.RefreshStoredVisual(false);return;}
            size=Mathf.Clamp(scale,.9f,1.3f);Vector3 target=hip+rotation*new Vector3(-.30f*size,-.075f*size,.045f*size);
            // Use the same inferred pelvis as the body, not the view or controller yaw.
            if(!ready||Vector3.Distance(target,previousPosition)>.45f)sway=0;
            else sway=Mathf.Lerp(sway,Mathf.Clamp(Vector3.Dot(target-previousPosition,rotation*Vector3.forward)*-90,-5,5),.20f);
            previousPosition=target;transform.SetPositionAndRotation(target,rotation);ready=true;
            if(pouch){pouch.gameObject.SetActive(true);pouch.localScale=Vector3.one*size;pouch.localRotation=Quaternion.Euler(sway,0,sway*.35f);}
            seat.localPosition=pouch.localRotation*new Vector3(0,.075f*size,0);seat.localRotation=pouch.localRotation;
        }
        void FixedUpdate(){RefreshPose();if(stored&&!Contains(stored)){stored=null;storageAnnounced=false;}if(stored&&stored.Settled&&!storageAnnounced){storageAnnounced=true;if(chapter)chapter.InterfaceCue(stored.Medal?"MEDAL SECURED IN LEFT SATCHEL":"PURSE SECURED IN LEFT SATCHEL");}}
        void AfterAvatarPose(){if(!isActiveAndEnabled)return;RefreshPose();if(stored&&Contains(stored))stored.RefreshStoredVisual(ready);}
        void LateUpdate(){if(!avatar)AfterAvatarPose();}
        public bool CanRetrieve(CampaignPencilGrip item,EuphoriaGrab grab){
            if(!Usable||!Contains(item)||!grab||!grab.hand||!grab.TrackingReady||!grab.hand.Available||grab.hand.Suspended)return false;
            var hand=grab.hand;
            if(hand.Trigger>.55f||hand.Body.linearVelocity.sqrMagnitude>2.25f)return false;
            Vector3 grip=item.GripPointNear(hand.GrabPoint);return Vector3.Distance(hand.GrabPoint,grip)<.105f&&Vector3.Distance(hand.target.position,grip)<.20f;
        }
        public bool TryStore(CampaignPencilGrip item,EuphoriaGrab grab,Vector3 velocity){
            if(!Usable||!item||!item.Purse||(item.Medal!=(chapter.State==CampaignChapter.Phase.Registered))||!item.Detached||item.Stowed||stored||!grab||!grab.TrackingReady||!grab.hand||!grab.hand.Available||grab.hand.Suspended||grab.hand.Grip>=.30f||item.Blocked||velocity.sqrMagnitude>2.25f)return false;
            Vector3 local=transform.InverseTransformPoint(item.transform.position);if(!InsertionZone(local,size))return false;
            if(Vector3.Distance(grab.hand.target.position,item.transform.position)>.20f)return false;
            Vector3 delta=seat.position-item.transform.position;
            if(delta.sqrMagnitude>.0001f&&Physics.SphereCast(item.transform.position,item.Medal?.025f:.043f,delta.normalized,out _,delta.magnitude,SceneMask,QueryTriggerInteraction.Ignore))return false;
            int count=Physics.OverlapSphereNonAlloc(seat.position,.075f,nearby,SceneMask,QueryTriggerInteraction.Ignore);
            if(count>=nearby.Length||count>0)return false;
            stored=item;storageAnnounced=false;item.StowSmooth(seat);Cue(grab,.30f);return true;
        }
        public void OnRetrieved(CampaignPencilGrip item,EuphoriaGrab grab){if(stored!=item)return;stored=null;storageAnnounced=false;Cue(grab,.18f);if(chapter)chapter.InterfaceCue(item.Medal?"MEDAL RETRIEVED":"PURSE RETRIEVED");}
        void Cue(EuphoriaGrab grab,float strength){
            if(rustleSource&&rustle){rustleSource.pitch=strength>.2f?.92f:1.12f;rustleSource.PlayOneShot(rustle,.36f);}
            if(EuphoriaQuestPlayer.HapticsOn&&grab){var d=InputDevices.GetDeviceAtXRNode(grab.node);if(d.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)d.SendHapticImpulse(0,strength,.065f);}
        }
        static Vector3 Ring(int i,float rx,float rz,float y){
            float a=i*Mathf.PI*2/24;float x=Mathf.Cos(a),z=Mathf.Sin(a);return new Vector3(Mathf.Sign(x)*Mathf.Sqrt(Mathf.Abs(x))*rx,y,Mathf.Sign(z)*Mathf.Sqrt(Mathf.Abs(z))*rz);
        }
        void BuildBag(Material leather,Material lining,Material thread){
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();var inner=new List<int>();
            // The mouth is genuinely open. Outer and inner shells meet at a rolled lip; inner floor closes only the bottom.
            float[] ys={-.115f,-.098f,.065f,.105f,.105f,-.075f};
            float[] xs={.076f,.101f,.106f,.106f,.088f,.079f};
            float[] zs={.063f,.083f,.087f,.087f,.071f,.060f};
            for(int r=0;r<ys.Length;r++)for(int i=0;i<=24;i++){vertices.Add(Ring(i%24,xs[r],zs[r],ys[r]));uv.Add(new Vector2(i/24f,r*.32f));}
            for(int r=0;r<ys.Length-1;r++)for(int i=0;i<24;i++){int a=r*25+i,b=a+1,c=a+25,d=c+1;var list=r>=4?inner:tris;list.Add(a);list.Add(c);list.Add(b);list.Add(b);list.Add(c);list.Add(d);}
            int center=vertices.Count;vertices.Add(new Vector3(0,-.075f,0));uv.Add(new Vector2(.5f,.5f));
            for(int i=0;i<24;i++){inner.Add(center);inner.Add(5*25+i+1);inner.Add(5*25+i);}
            int bottom=vertices.Count;vertices.Add(new Vector3(0,-.115f,0));uv.Add(new Vector2(.5f,.5f));for(int i=0;i<24;i++){tris.Add(bottom);tris.Add(i);tris.Add(i+1);}
            var mesh=new Mesh{name="Open double-wall leather pouch"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=2;mesh.SetTriangles(tris,0);mesh.SetTriangles(inner,1);mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var shell=new GameObject("Curved leather shell and lining");shell.transform.SetParent(pouch,false);shell.AddComponent<MeshFilter>().sharedMesh=mesh;shell.AddComponent<MeshRenderer>().sharedMaterials=new[]{leather,lining};
            // Two strap loops, mounted on the body-facing side only. No holster on the right.
            for(int i=-1;i<=1;i+=2){CampaignWorld.Visual(pouch,PrimitiveType.Cube,"Leather belt loop",new Vector3(.101f,.084f,i*.050f),new Vector3(.026f,.13f,.035f),leather,Quaternion.Euler(0,0,-12));CampaignWorld.Visual(pouch,PrimitiveType.Cube,"Inward belt attachment",new Vector3(.138f,.143f,i*.050f),new Vector3(.090f,.019f,.035f),leather,Quaternion.Euler(0,0,10));}
            // Stitch marks share one small mesh instead of dozens of renderer objects.
            var sv=new List<Vector3>();var si=new List<int>();var su=new List<Vector2>();
            for(int row=0;row<2;row++)for(int i=0;i<32;i++){
                float angle=i*Mathf.PI*2/32;float x=Mathf.Cos(angle),z=Mathf.Sin(angle);Vector3 normal=new Vector3(x,0,z);Vector3 tangent=Vector3.Cross(Vector3.up,normal);
                Vector3 pos=new Vector3(Mathf.Sign(x)*Mathf.Sqrt(Mathf.Abs(x))*.107f,row==0?.084f:-.075f,Mathf.Sign(z)*Mathf.Sqrt(Mathf.Abs(z))*.088f)+normal*.002f;
                int j=sv.Count;sv.Add(pos-tangent*.004f-Vector3.up*.0013f);sv.Add(pos+tangent*.004f-Vector3.up*.0013f);sv.Add(pos+tangent*.004f+Vector3.up*.0013f);sv.Add(pos-tangent*.004f+Vector3.up*.0013f);su.Add(Vector2.zero);su.Add(Vector2.right);su.Add(Vector2.one);su.Add(Vector2.up);si.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
            }
            var stitches=new Mesh{name="Combined saddle stitching"};stitches.SetVertices(sv);stitches.SetUVs(0,su);stitches.SetTriangles(si,0);stitches.RecalculateNormals();stitches.RecalculateBounds();meshes.Add(stitches);
            var stitch=new GameObject("Saddle stitch seams");stitch.transform.SetParent(pouch,false);stitch.AddComponent<MeshFilter>().sharedMesh=stitches;var renderer=stitch.AddComponent<MeshRenderer>();renderer.sharedMaterial=thread;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void OnDestroy(){if(avatar)avatar.WaistUpdated-=AfterAvatarPose;if(rustle)Destroy(rustle);foreach(var mesh in meshes)if(mesh)Destroy(mesh);}
    }
}
