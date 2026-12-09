using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.Rendering.PostProcessing;
namespace EuphoriaVR {
    // App-frame intervals are not compositor dropped-frame counts. Unsupported metrics stay unavailable.
    public sealed class CampaignPerformance : MonoBehaviour {
        public float Fps {get;private set;}
        public double CpuMs {get;private set;}
        public double GpuMs {get;private set;}
        public int Profile {get;private set;}
        public static float FogScale=>0f;
        public static float GlowScale=>PlayerPrefs.GetInt("Euphoria.GlowLevel",1)==0?0:PlayerPrefs.GetInt("Euphoria.GlowLevel",1)==2?1f:.55f;
        public static bool GradeEnabled=>PlayerPrefs.GetInt("Euphoria.ColorGrade",1)!=0;
        // Quest recovery: leave stereo eye targets owned by OpenXR, even before the loader starts.
        public static bool QuestRecovery {
            get {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        public static int ResolveEnvironmentShadowLevel(int saved)=>saved==0?0:1;
        public static int ShadowLevel=>ResolveEnvironmentShadowLevel(PlayerPrefs.GetInt("Euphoria.EnvironmentShadows",1));
        public static float EnvironmentShadowDistance(int profile,bool on)=>on?(profile==0?16f:24f):0f;
        public static float EnvironmentShadowStrength(bool on)=>on?.28f:0f;
        public static LightShadows EnvironmentShadowMode(bool on)=>on?LightShadows.Soft:LightShadows.None;
        public static int BloomLevel=>Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.Bloom",2),0,3);
        public static string BloomLabel=>BloomLevel==0?"OFF":BloomLevel==1?"LOW":BloomLevel==2?"MEDIUM":"HIGH";
        PostProcessLayer bloomLayer;
        PostProcessProfile bloomProfile;
        Bloom bloom;
        bool bloomUnavailable;
        public void CycleBloom(){
            if(QuestRecovery)return;
            PlayerPrefs.SetInt("Euphoria.Bloom",(BloomLevel+1)%4);PlayerPrefs.Save();ApplyBloom();skipFrame=true;
        }
        public static void ApplyEnvironmentShadows(int profile){
            bool on=!QuestRecovery&&ShadowLevel!=0;
            QualitySettings.shadows=on?ShadowQuality.All:ShadowQuality.Disable;
            QualitySettings.shadowDistance=EnvironmentShadowDistance(profile,on);
            QualitySettings.shadowResolution=UnityEngine.ShadowResolution.Medium;
            QualitySettings.shadowCascades=0;
            var sun=RenderSettings.sun;
            if(sun){sun.shadows=EnvironmentShadowMode(on);sun.shadowStrength=EnvironmentShadowStrength(on);sun.shadowCustomResolution=1024;}
        }
        void ApplyBloom(){
            if(QuestRecovery){
                // Never attach a post-processing layer or copy the stereo eye texture on Quest.
                if(bloomLayer)bloomLayer.enabled=false;
                return;
            }
            if(bloomUnavailable)return;
            var camera=Camera.main;
            if(!camera)return;
            if(BloomLevel==0&&!bloomLayer)return;
            if(!bloomLayer){
                var resources=Resources.Load<PostProcessResources>("EuphoriaPostProcessResources");
#if UNITY_EDITOR
                if(!resources)resources=UnityEditor.AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
#endif
                if(!resources){bloomUnavailable=true;Debug.LogWarning("Bloom resources missing; camera remains unmodified.");return;}
                try{
                    bloomLayer=camera.gameObject.AddComponent<PostProcessLayer>();
                    bloomLayer.Init(resources);
                    bloomLayer.volumeTrigger=camera.transform;
                    bloomLayer.volumeLayer=1<<camera.gameObject.layer;
                    bloomLayer.antialiasingMode=PostProcessLayer.Antialiasing.None;
                    bloomLayer.stopNaNPropagation=false;
                    bloomLayer.finalBlitToCameraTarget=false;
                    bloomLayer.fog.enabled=false;
                    var volume=camera.gameObject.AddComponent<PostProcessVolume>();
                    volume.isGlobal=true;volume.priority=100;
                    bloomProfile=ScriptableObject.CreateInstance<PostProcessProfile>();
                    bloom=bloomProfile.AddSettings<Bloom>();
                    bloom.enabled.Override(true);bloom.fastMode.Override(true);
                    bloom.threshold.Override(.78f);bloom.softKnee.Override(.55f);
                    bloom.diffusion.Override(4f);bloom.anamorphicRatio.Override(0f);
                    bloom.dirtIntensity.Override(0f);bloom.color.Override(Color.white);
                    volume.sharedProfile=bloomProfile;
                    // LDR bloom is genuine screen-space filtering and keeps the existing MSAA eye target format.
                    camera.allowHDR=false;
                }catch(Exception ex){if(bloomLayer)bloomLayer.enabled=false;bloomUnavailable=true;Debug.LogWarning("Bloom initialization failed: "+ex.Message);return;}
            }
            bloom.intensity.Override(BloomLevel==1?1.25f:BloomLevel==2?2.5f:4f);
            bloom.enabled.Override(BloomLevel!=0);
            bloomLayer.enabled=BloomLevel!=0;
        }
        void OnDestroy(){if(bloomLayer)bloomLayer.enabled=false;if(bloomProfile)Destroy(bloomProfile);}
        const string MsaaKey="Euphoria.MSAA";
        // -1 follows the quality preset; explicit choices survive preset changes and scene loads.
        public static int MsaaChoice {get {int value=PlayerPrefs.GetInt(MsaaKey,-1);return value==0||value==2||value==4?value:-1;}}
        public static int ResolveMsaa(int choice,int profile)=>choice==0||choice==2||choice==4?choice:profile==0?2:4;
        public int RequestedMsaa=>QuestRecovery?2:ResolveMsaa(MsaaChoice,Profile);
        public string MsaaLabel=>QuestRecovery?"2X (LOCKED)":MsaaChoice<0?$"AUTO ({RequestedMsaa}X)":MsaaChoice==0?"OFF":$"{MsaaChoice}X";
        XRDisplaySubsystem msaaDisplay;
        int lastXrMsaa=-1;
        public void CycleMsaa(){
            if(QuestRecovery)return;
            int choice=MsaaChoice;
            PlayerPrefs.SetInt(MsaaKey,choice<0?0:choice==0?2:choice==2?4:-1);
            PlayerPrefs.Save();ApplyMsaa();skipFrame=true;
        }
        void ApplyMsaa(){
            // Android bootstrap sets 2x once; never renegotiate a running XR swapchain during recovery.
            if(QuestRecovery)return;
            int samples=RequestedMsaa;
            if(QualitySettings.antiAliasing!=samples)QualitySettings.antiAliasing=samples;
            // XR uses 1 sample when AA is off; avoid rebuilding swapchains on every polling tick.
            if(display==null||!display.running)return;
            int xrSamples=Mathf.Max(1,samples);
            if(msaaDisplay==display&&lastXrMsaa==xrSamples)return;
            msaaDisplay=display;lastXrMsaa=xrSamples;
            try{display.SetMSAALevel(xrSamples);}
            catch(Exception e){Debug.LogWarning("XR MSAA request unavailable: "+e.Message);}
        }
        public string EffectsLabel=>QuestRecovery?$"XR RECOVERY | BLOOM OFF | SHADOWS OFF":$"BLOOM {(bloomUnavailable?"UNAVAILABLE":BloomLabel)} | SUN {GlowScale:F2} | ENV SHADOWS {(ShadowLevel==0?"OFF":"SOFT")}";
        public void CycleFog(){/* Legacy compatibility: fog permanently disabled. */}public void CycleGlow(){CycleOption("Euphoria.GlowLevel");}public void CycleShadows(){if(QuestRecovery)return;PlayerPrefs.SetInt("Euphoria.EnvironmentShadows",ShadowLevel==0?1:0);PlayerPrefs.Save();ApplyEnvironmentShadows(Profile);skipFrame=true;}
        public void ToggleGrade(){PlayerPrefs.SetInt("Euphoria.ColorGrade",GradeEnabled?0:1);PlayerPrefs.Save();Apply();}
        void CycleOption(string key){PlayerPrefs.SetInt(key,(PlayerPrefs.GetInt(key,1)+1)%3);PlayerPrefs.Save();Apply();skipFrame=true;}
        public string Label=>Profile==0?"COMFORT":Profile==1?"BALANCED":"DETAIL";
        public string Readout {get;private set;}="Awaiting measurements";
        public string ReportStatus {get;private set;}="Benchmark records automatically.";
        public float RefreshHz {get;private set;}
        static bool currentAlley;
        public static void SetArea(bool alley){currentAlley=alley;CampaignWorld.ApplyAtmosphere(Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1),0,2),alley);}
        // Fixed bins, 0.5 ms resolution through 500 ms, then overflow. No per-frame allocations.
        sealed class Bucket {
            public readonly int[] hist=new int[1002];
            public long count,over,spikes,budgetN; public double sum,worst,cpu,gpu;public int cpuN,gpuN;
            public void Add(float ms,float budget){
                count++;sum+=ms;worst=Math.Max(worst,ms);hist[Mathf.Min(1001,Mathf.FloorToInt(ms*2))]++;
                if(budget>0){budgetN++;if(ms>budget*1.1f)over++;}if(ms>=50)spikes++;
            }
            public double Percentile(double q){if(count==0)return 0;long target=(long)Math.Ceiling(count*q),n=0;for(int i=0;i<hist.Length;i++){n+=hist[i];if(n>=target)return i==1001?500.5:(i+1)*.5;}return worst;}
        }
        const int PhaseCount=13; // enum 0..11 plus explicit transition bucket
        readonly Bucket[,] buckets=new Bucket[3,PhaseCount];
        readonly List<XRDisplaySubsystem> displays=new();
        readonly FrameTiming[] timings=new FrameTiming[1];
        CampaignChapter chapter; XRDisplaySubsystem display;
        float elapsed;int frames;bool xrWasActive,skipFrame=true;float nextDiscover;
        readonly Queue<string> recentErrors=new();int errorCount,warningCount;
        void OnEnable(){Application.logMessageReceived+=RecordLog;}
        void OnDisable(){Application.logMessageReceived-=RecordLog;}
        void RecordLog(string message,string stack,LogType type){
            if(type==LogType.Log)return;
            if(type==LogType.Warning)warningCount++;else errorCount++;
            if(recentErrors.Count>=40)recentErrors.Dequeue();
            string entry=$"{Time.unscaledTime:F2}s | {(chapter?chapter.State.ToString():"Startup")} | {type} | {message}";
            if(type!=LogType.Warning&&!string.IsNullOrEmpty(stack))entry+="\n"+stack;
            recentErrors.Enqueue(entry.Length>2400?entry.Substring(0,2400):entry);
        }
        float Budget=>RefreshHz>0?1000f/RefreshHz:0;
        void Start(){
            chapter=GetComponent<CampaignChapter>();
            for(int p=0;p<3;p++)for(int i=0;i<PhaseCount;i++)buckets[p,i]=new Bucket();
            Profile=Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1),0,2);Apply();DiscoverDisplay();
        }
        void DiscoverDisplay(){
            displays.Clear();SubsystemManager.GetSubsystems(displays);display=null;
            foreach(var d in displays)if(d.running){display=d;break;}
            RefreshHz=display!=null&&display.TryGetDisplayRefreshRate(out float hz)&&hz>1?hz:0;
            if(display==null){msaaDisplay=null;lastXrMsaa=-1;}
            ApplyMsaa();nextDiscover=Time.unscaledTime+2f;
        }
        public void Cycle(){Profile=(Profile+1)%3;PlayerPrefs.SetInt("Euphoria.CampaignGraphics",Profile);PlayerPrefs.Save();Apply();skipFrame=true;}
        void Apply(){
            CampaignWorld.ApplyAtmosphere(Profile,currentAlley);
            ApplyMsaa();
            ApplyEnvironmentShadows(Profile);
            ApplyBloom();
            QualitySettings.shadowCascades=0;QualitySettings.shadowCascade2Split=.38f;QualitySettings.lodBias=Profile==0?.78f:Profile==1?1f:1.20f;
            QualitySettings.shadowProjection=ShadowProjection.StableFit;
            QualitySettings.pixelLightCount=1;
            // Keep simulation and render cadence independent; XR runtime owns actual display refresh.
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=1;
            QualitySettings.realtimeReflectionProbes=false;
            xrWasActive=XRSettings.isDeviceActive;
            if(xrWasActive&&!QuestRecovery){
                try{XRSettings.renderViewportScale=Profile==0?.85f:Profile==1?.95f:1f;}
                catch(Exception e){Debug.LogWarning("Campaign render scale unavailable: "+e.Message);}
            }
        }
        void OnApplicationFocus(bool focused){skipFrame=true;elapsed=0;frames=0;}
        void OnApplicationPause(bool paused){skipFrame=true;elapsed=0;frames=0;}
        static bool Valid(double value)=>value>0&&!double.IsNaN(value)&&!double.IsInfinity(value);
        void Update(){
            if(XRSettings.isDeviceActive!=xrWasActive){msaaDisplay=null;lastXrMsaa=-1;Apply();DiscoverDisplay();skipFrame=true;}
            if(Time.unscaledTime>=nextDiscover){DiscoverDisplay();if(!QuestRecovery&&!bloomLayer&&!bloomUnavailable&&BloomLevel!=0)ApplyBloom();}
            if(!Application.isFocused||!chapter||!chapter.Player||!chapter.Player.HeadReady||!xrWasActive){skipFrame=true;elapsed=0;frames=0;return;}
            if(skipFrame){skipFrame=false;return;}
            float dt=Time.unscaledDeltaTime;if(dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            int phase=chapter.IsTransitioning?12:chapter.IsMenu?0:(int)chapter.State;
            bool recording=chapter.IsTransitioning||chapter.IsMenu||!chapter.Player.MenuOpen;
            var bucket=buckets[Profile,Mathf.Clamp(phase,0,PhaseCount-1)];
            if(recording)bucket.Add(dt*1000f,Budget);
            FrameTimingManager.CaptureFrameTimings();elapsed+=dt;frames++;
            if(elapsed<1f)return;
            Fps=frames/elapsed;elapsed=0;frames=0;CpuMs=GpuMs=0;
            if(FrameTimingManager.GetLatestTimings(1,timings)>0){
                if(Valid(timings[0].cpuFrameTime))CpuMs=timings[0].cpuFrameTime;
                if(Valid(timings[0].gpuFrameTime))GpuMs=timings[0].gpuFrameTime;
            }
            if(display!=null&&display.running&&display.TryGetAppGPUTimeLastFrame(out float seconds)&&Valid(seconds))GpuMs=seconds*1000.0;
            if(recording){if(Valid(CpuMs)){bucket.cpu+=CpuMs;bucket.cpuN++;}if(Valid(GpuMs)){bucket.gpu+=GpuMs;bucket.gpuN++;}}
            Readout=$"{Fps:0} FPS | CPU {(Valid(CpuMs)?CpuMs.ToString("0.0"):"--")} | GPU {(Valid(GpuMs)?GpuMs.ToString("0.0"):"--")} ms";
        }
        static string N(double x)=>x.ToString("0.00",CultureInfo.InvariantCulture);
        public void SaveReport(){
            // Explicit menu action only: no disk writes or CSV generation during gameplay.
            var csv=new StringBuilder(4096);
            csv.AppendLine("profile,phase,frames,seconds,app_fps,p95_interval_ms,p99_interval_ms,worst_interval_ms,over_budget_10pct,budget_known_frames,spikes_50ms,cpu_sample_avg_ms,cpu_samples,gpu_sample_avg_ms,gpu_samples");
            long total=0;
            for(int p=0;p<3;p++)for(int i=0;i<PhaseCount;i++){
                var b=buckets[p,i];if(b==null||b.count==0)continue;total+=b.count;
                csv.Append(p==0?"Comfort":p==1?"Balanced":"Detail").Append(',').Append(i==12?"Transition":((CampaignChapter.Phase)i).ToString()).Append(',').Append(b.count).Append(',').Append(N(b.sum/1000)).Append(',').Append(N(b.count*1000/b.sum)).Append(',').Append(N(b.Percentile(.95))).Append(',').Append(N(b.Percentile(.99))).Append(',').Append(N(b.worst)).Append(',').Append(b.over).Append(',').Append(b.budgetN).Append(',').Append(b.spikes).Append(',').Append(b.cpuN>0?N(b.cpu/b.cpuN):"").Append(',').Append(b.cpuN).Append(',').Append(b.gpuN>0?N(b.gpu/b.gpuN):"").Append(',').Append(b.gpuN).AppendLine();
            }
            try{
                string folder=Application.persistentDataPath;
                File.WriteAllText(Path.Combine(folder,"euphoria-performance.csv"),csv.ToString());
                File.WriteAllText(Path.Combine(folder,"euphoria-performance-device.txt"),"Device: "+SystemInfo.deviceModel+"\nUnity: "+Application.unityVersion+"\nBuild: "+Application.version+"\nXR recovery: "+QuestRecovery+"\nBloom: "+(QuestRecovery?"OFF (recovery)":BloomLabel)+"\nEnvironment shadows: "+(!QuestRecovery&&ShadowLevel!=0?"SOFT":"OFF")+"\nMSAA preference: "+MsaaLabel+" (requested, not measured)\nRefresh at export: "+N(RefreshHz)+" Hz (0 = unavailable)\nApp interval statistics, not compositor stale frames. CPU/GPU sampled once per second. Percentiles are histogram upper bounds; 500.5 ms indicates overflow.\n");
                var diagnostics=new StringBuilder(4096);
                diagnostics.AppendLine("Euphoria local runtime diagnostics").AppendLine("Device: "+SystemInfo.deviceModel).AppendLine("Unity: "+Application.unityVersion).AppendLine("Build: "+Application.version).AppendLine($"Warnings: {warningCount}; errors/assertions/exceptions: {errorCount}").AppendLine("Last 40 messages (bounded).");
                foreach(var entry in recentErrors)diagnostics.AppendLine(entry);
                File.WriteAllText(Path.Combine(folder,"euphoria-runtime-diagnostics.txt"),diagnostics.ToString());
                ReportStatus=total==0?"Saved diagnostics; no headset samples":$"Saved {total} frames and diagnostics";Debug.Log("Euphoria benchmark: "+folder+"/euphoria-performance.csv");
            }catch(Exception e){ReportStatus="Export failed; see log.";Debug.LogWarning(e.Message);}
            skipFrame=true;
        }
    }
}
