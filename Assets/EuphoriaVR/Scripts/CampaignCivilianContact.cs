using UnityEngine;
namespace EuphoriaVR {
    // Walking citizens use cheap solid kinematic hit proxies. Only contacted citizens allocate a physical rig.
    public sealed class CampaignCivilianContact:MonoBehaviour {
        CampaignWorld world;CampaignTownMotion motion;CampaignChapter chapter;string role;Color coat;bool essential,converted;
        Rigidbody proxy;readonly System.Collections.Generic.List<Collider> hitShapes=new();
        public void Setup(CampaignWorld owner,CampaignTownMotion actor,string identity,Color jacket,bool keepMissionActor){
            world=owner;motion=actor;chapter=GetComponentInParent<CampaignChapter>();role=identity;coat=jacket;essential=keepMissionActor;
            gameObject.layer=EuphoriaRig.BodyLayer;proxy=gameObject.AddComponent<Rigidbody>();proxy.isKinematic=true;proxy.useGravity=false;proxy.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            void Shape(Transform parent,Vector3 local,float radius,float height){
                if(!parent)return;var g=new GameObject("Civilian physical contact");g.layer=EuphoriaRig.BodyLayer;g.transform.SetParent(parent,false);g.transform.localPosition=local;var col=g.AddComponent<CapsuleCollider>();col.radius=radius;col.height=height;hitShapes.Add(col);
            }
            if(motion&&motion.Continuous){Shape(transform.Find("Head"),Vector3.zero,.115f,.32f);Shape(transform.Find("Chest"),Vector3.zero,.17f,.36f);Shape(transform.Find("Pelvis"),Vector3.zero,.15f,.30f);
                foreach(string side in new[]{"Left ","Right "}){Shape(transform.Find(side+"Upper Arm"),Vector3.zero,.065f,.32f);Shape(transform.Find(side+"Forearm"),Vector3.zero,.055f,.26f);Shape(transform.Find(side+"Hand"),Vector3.zero,.047f,.15f);Shape(transform.Find(side+"Thigh"),Vector3.zero,.085f,.43f);Shape(transform.Find(side+"Shin"),Vector3.zero,.065f,.43f);}
            }else{Shape(transform,new Vector3(0,1.20f,0),.20f,.69f);Shape(motion?motion.Head:null,Vector3.zero,.115f,.30f);}
        }
        void OnCollisionEnter(Collision collision){
            if(converted||!chapter||chapter.GameplayPaused||collision.contactCount==0||!collision.rigidbody)return;var hand=collision.rigidbody.GetComponent<EuphoriaPhysicalHand>();if(!hand||!hand.Body)return;
            var contact=collision.GetContact(0);Vector3 toward=contact.point-hand.Body.worldCenterOfMass;if(toward.sqrMagnitude<.0001f)toward=transform.position+Vector3.up*1.2f-hand.Body.worldCenterOfMass;
            float normalSpeed=Mathf.Abs(Vector3.Dot(collision.relativeVelocity,contact.normal)),impulse=collision.impulse.magnitude;
            if(!hand.ConsumePunch(normalSpeed,impulse,toward,out float speed))return;
            if(essential){motion.ReactToHit(toward);hand.PunchFeedback(speed,true);chapter.PlayPunchCue(contact.point,speed,true);return;}
            converted=true;var pose=motion?motion.CapturePhysicalPose():null;var existingSkin=motion?motion.VisualSkin:null;Vector3 position=transform.position;Quaternion facing=transform.rotation;if(motion&&!motion.Continuous)facing*=Quaternion.Euler(0,180,0);
            // Disable proxy before spawning physical limbs, preserving the actual current ground location.
            foreach(var shape in hitShapes)if(shape)shape.enabled=false;if(motion)motion.enabled=false;proxy.detectCollisions=false;
            var g=new GameObject(name+" / physical");g.transform.SetParent(world.transform,false);g.transform.position=position;
            var rig=g.AddComponent<EuphoriaRig>();rig.enableSelectiveSelfCollision=false;rig.muscleStrength=.95f;
            Vector3 feet=new Vector3(position.x,EuphoriaRig.SpawnOriginY(position.y),position.z);rig.Build(feet,role,existingSkin);
            rig.AdoptAnimatedPose(pose,feet,facing);
            Rigidbody body=rig.pelvis;float best=float.PositiveInfinity;
            foreach(var rb in g.GetComponentsInChildren<Rigidbody>()){float distance=(rb.worldCenterOfMass-contact.point).sqrMagnitude;if(distance<best){best=distance;body=rb;}}
            rig.Balance.AutoGetUp=true;
            var skin=g.GetComponentInChildren<EuphoriaSmoothHuman>();if(skin&&skin!=existingSkin)skin.SetWesternPalette(false,false,coat);
            var fighter=g.AddComponent<CampaignOpponent>();fighter.Setup(chapter,rig,true);fighter.EnterPhysics();fighter.Hostile=true;world.TrackContact(rig.pelvis.transform,.85f,.70f);
            gameObject.SetActive(false);Destroy(gameObject);
            EuphoriaImpactContact.ApplyPunch(rig,body,hand,contact.point,speed,impulse,true);
        }
    }
}
