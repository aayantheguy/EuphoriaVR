using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Optional, session-only optical softness. No PPv2, depth prepass, bloom, or camera stack.
    // Environment shaders encode distance in opaque alpha; foreground opaque actors stay alpha=1.
    [RequireComponent(typeof(Camera))]
    public sealed class CampaignDistanceBlur : MonoBehaviour {
        static readonly int Mask=Shader.PropertyToID("_CampaignDofMask");
        static readonly int Eye=Shader.PropertyToID("_EyeSlice");
        public static bool Active {get;private set;}
        Material material;
        bool rejected;
        void OnEnable(){
            rejected=false;
            var shader=Resources.Load<Shader>("CampaignDistanceBlur");
            if(!SystemInfo.supportsImageEffects||!shader||!shader.isSupported){
                Reject("Image effects unavailable");return;
            }
            if(XRSettings.isDeviceActive){
                var desc=XRSettings.eyeTextureDesc;
                if(desc.dimension==TextureDimension.Tex2DArray&&(!SystemInfo.supports2DArrayTextures||desc.volumeDepth!=2)){
                    Reject("Unsupported stereo target");return;
                }
                if(!GraphicsFormatUtility.HasAlphaChannel(desc.graphicsFormat)){
                    Reject("XR target has no alpha mask");return;
                }
            }
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};Active=true;
        }
        void OnPreCull(){Shader.SetGlobalFloat(Mask,Active&&!rejected&&material?1f:0f);}
        void OnPostRender(){Shader.SetGlobalFloat(Mask,0f);}
        void OnDisable(){
            Shader.SetGlobalFloat(Mask,0f);Active=false;
            if(material){Destroy(material);material=null;}
        }
        void Reject(string reason){
            if(!rejected)Debug.LogWarning("Distance blur disabled: "+reason);
            rejected=true;enabled=false;
        }
        static bool ArrayTarget(RenderTexture t)=>t&&t.dimension==TextureDimension.Tex2DArray&&t.volumeDepth==2;
        static void Copy(RenderTexture src,RenderTexture dst){
            if(ArrayTarget(src)&&ArrayTarget(dst)){
                for(int eye=0;eye<2;eye++)Graphics.Blit(src,dst,eye,eye);
            }else Graphics.Blit(src,dst);
        }
        // Run before transparent UI, window glass, and particles.
        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture src,RenderTexture dst){
            if(!material||!src||!GraphicsFormatUtility.HasAlphaChannel(src.graphicsFormat)){
                Copy(src,dst);Reject("Missing compatible opaque color mask");return;
            }
            bool array=ArrayTarget(src)&&ArrayTarget(dst);
            bool mono=src.dimension==TextureDimension.Tex2D&&(!dst||dst.dimension==TextureDimension.Tex2D);
            if((!array&&!mono)||(XRSettings.isDeviceActive&&(!dst||src.antiAliasing>1))){
                Copy(src,dst);Reject("Unsupported stereo resolve layout");return;
            }
            try{
                if(array){
                    material.EnableKeyword("EUPHORIA_DOF_ARRAY");
                    // Explicitly render each texture-array slice; never sample the other eye.
                    for(int eye=0;eye<2;eye++){
                        material.SetFloat(Eye,eye);
                        Graphics.Blit(src,dst,material,0,eye);
                    }
                }else{
                    material.DisableKeyword("EUPHORIA_DOF_ARRAY");
                    Graphics.Blit(src,dst,material,0);
                }
            }catch(System.Exception ex){
                Copy(src,dst);Reject(ex.Message);
            }
        }
    }
}
