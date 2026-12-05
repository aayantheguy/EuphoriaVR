using UnityEngine;
namespace EuphoriaVR {
    public sealed class CampaignTownMotion:MonoBehaviour{
        public readonly Transform[] Legs=new Transform[2],Boots=new Transform[2],Arms=new Transform[2],Hands=new Transform[2];
        public Transform Head;Vector3 last;float cycle;bool ready;
        void LateUpdate(){
            if(!ready){last=transform.position;ready=true;return;}
            float dt=Mathf.Max(.001f,Time.deltaTime);float speed=Vector3.Distance(transform.position,last)/dt;last=transform.position;
            cycle+=dt*(speed>.05f?speed*7f:1.6f);
            float amount=Mathf.Clamp01(speed/.85f);
            for(int i=0;i<2;i++){if(!Legs[i]||!Boots[i]||!Arms[i]||!Hands[i])continue;float s=i==0?-1:1;float wave=Mathf.Sin(cycle+i*Mathf.PI);
                Legs[i].localRotation=Quaternion.Euler(wave*20*amount,0,0);
                Boots[i].localPosition=new Vector3(s*.105f,.13f+Mathf.Max(0,wave)*.085f*amount,-.035f+wave*.16f*amount);
                Arms[i].localRotation=Quaternion.Euler(-wave*18*amount+Mathf.Sin(cycle)*1.5f,0,s*9);
                Hands[i].localPosition=new Vector3(s*.25f,.84f,-wave*.10f*amount);
            }
        }
    }
}
