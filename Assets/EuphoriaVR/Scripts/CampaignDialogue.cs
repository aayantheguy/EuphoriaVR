using System.Text;
using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // Voice-only conversation playback. No text rendering, choices or input ownership.
    public sealed class CampaignDialogue:MonoBehaviour {
        CampaignChapter chapter;AudioSource voice;Transform speaker;bool paused;
        readonly HashSet<string> missing=new();
        public bool Playing=>voice&&(voice.isPlaying||paused&&voice.clip!=null);
        public void Setup(EuphoriaQuestPlayer player,CampaignChapter owner){
            chapter=owner;var root=new GameObject("Positional character voice");root.transform.SetParent(transform,false);
            voice=root.AddComponent<AudioSource>();voice.playOnAwake=false;voice.loop=false;voice.spatialBlend=1;voice.dopplerLevel=0;voice.minDistance=1.2f;voice.maxDistance=22;voice.rolloffMode=AudioRolloffMode.Logarithmic;
        }
        public float Play(string id,Transform anchor,float fallback){
            Cancel();if(!voice)return fallback;
            var clip=Resources.Load<AudioClip>("CampaignVoices/"+id);
            if(!clip){if(missing.Add(id))Debug.LogWarning("Missing campaign voice: "+id);return fallback;}
            speaker=anchor;voice.clip=clip;voice.spatialBlend=speaker?1:0;voice.volume=chapter?chapter.VoiceVolume:1;
            if(speaker)voice.transform.position=speaker.position;voice.Play();return Mathf.Max(.1f,clip.length);
        }
        public void SetPaused(bool value){
            if(paused==value||!voice)return;paused=value;if(value){if(voice.isPlaying)voice.Pause();}else if(voice.clip)voice.UnPause();
        }
        public void Cancel(){paused=false;speaker=null;if(voice){voice.Stop();voice.clip=null;}}
        void LateUpdate(){if(!voice)return;if(speaker)voice.transform.position=speaker.position;if(chapter)voice.volume=chapter.VoiceVolume;}
        void OnDisable(){Cancel();}
        void OnDestroy(){Cancel();}
        public static string Wrap(string text,int columns){
            if(string.IsNullOrEmpty(text))return "";
            var result=new StringBuilder();int used=0;
            foreach(string word in text.Replace("\n"," ").Split(' ')){
                if(word.Length==0)continue;
                if(used>0&&used+1+word.Length>columns){result.Append('\n');used=0;}
                if(used>0){result.Append(' ');used++;}result.Append(word);used+=word.Length;
            }
            return result.ToString();
        }
    }
}
