using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // No claimed headset benchmark: the readouts below are measured only at runtime.
    public sealed class CampaignPerformance : MonoBehaviour {
        public float Fps {get;private set;}
        public double CpuMs {get;private set;}
        public double GpuMs {get;private set;}
        public int Profile {get;private set;}
        public string Label=>Profile==0?"COMFORT":Profile==1?"BALANCED":"DETAIL";
        public string Readout=>Fps>0?$"{Fps:0} FPS  |  CPU {(CpuMs>0?CpuMs.ToString("0.0"):"--")} ms  |  GPU {(GpuMs>0?GpuMs.ToString("0.0"):"--")} ms":"Awaiting measurements";
        static bool currentAlley;
        public static void SetArea(bool alley){currentAlley=alley;CampaignWorld.ApplyAtmosphere(Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1),0,2),alley);}
        float elapsed;int frames;bool xrWasActive;readonly FrameTiming[] timings=new FrameTiming[1];
        void Start(){Profile=Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1),0,2);Apply();}
        public void Cycle(){Profile=(Profile+1)%3;PlayerPrefs.SetInt("Euphoria.CampaignGraphics",Profile);PlayerPrefs.Save();Apply();}
        void Apply(){
            CampaignWorld.ApplyAtmosphere(Profile,currentAlley);
            QualitySettings.antiAliasing=Profile==0?2:4;
            QualitySettings.shadows=ShadowQuality.Disable;
            QualitySettings.pixelLightCount=1;
            QualitySettings.realtimeReflectionProbes=false;
            xrWasActive=XRSettings.isDeviceActive;
            if(xrWasActive){
                try{XRSettings.renderViewportScale=Profile==0?.85f:Profile==1?.95f:1f;}
                catch(System.Exception e){Debug.LogWarning("Campaign render scale unavailable: "+e.Message);}
            }
        }
        void Update(){
            if(XRSettings.isDeviceActive!=xrWasActive)Apply();
            if(!Application.isFocused){elapsed=0;frames=0;return;}
            FrameTimingManager.CaptureFrameTimings();elapsed+=Time.unscaledDeltaTime;frames++;
            if(elapsed<1f)return;Fps=frames/elapsed;elapsed=0;frames=0;
            if(FrameTimingManager.GetLatestTimings(1,timings)>0){CpuMs=timings[0].cpuFrameTime;GpuMs=timings[0].gpuFrameTime;}else{CpuMs=GpuMs=0;}
        }
    }
}
