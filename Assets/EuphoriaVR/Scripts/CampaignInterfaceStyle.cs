using UnityEngine;
namespace EuphoriaVR {
    // Shared campaign UI palette and locally saved, independent comfort preferences.
    public static class CampaignInterfaceStyle {
        public static readonly Color Gold=new Color(.93f,.72f,.41f),Ivory=new Color(.98f,.94f,.86f),Muted=new Color(.80f,.75f,.66f);
        public static readonly Color Charcoal=new Color(.035f,.028f,.021f,.94f),Tile=new Color(.115f,.105f,.095f),SelectedInk=new Color(.10f,.07f,.05f),Danger=new Color(.98f,.55f,.44f);
        public static bool Guides=>PlayerPrefs.GetInt("Euphoria.InterfaceGuides",1)!=0;
        public static bool PersistentObjective=>PlayerPrefs.GetInt("Euphoria.PersistentObjective",0)!=0;
        public static bool ReducedMotion=>PlayerPrefs.GetInt("Euphoria.InterfaceReducedMotion",0)!=0;
        public static int TextLevel=>Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.InterfaceText",0),0,2);
        public static float ReadScale=>TextLevel==0?1:TextLevel==1?1.12f:1.24f;
        public static string TextLabel=>TextLevel==0?"STANDARD":TextLevel==1?"LARGE":"EXTRA LARGE";
        public static string Label=>$"TEXT {TextLabel}  /  MOTION {(ReducedMotion?"REDUCED":"STANDARD")}\nGUIDES {(Guides?"ON":"OFF")}  /  OBJECTIVE {(PersistentObjective?"ALWAYS":"CONTEXTUAL")}";
        public static float OpeningScale(float u,bool reduced)=>reduced?1:Mathf.Lerp(.94f,1,Mathf.SmoothStep(0,1,Mathf.Clamp01(u)));
        public static string WrapLines(string value,int width){if(string.IsNullOrEmpty(value))return "";var lines=value.Split('\n');for(int i=0;i<lines.Length;i++)lines[i]=CampaignDialogue.Wrap(lines[i],width);return string.Join("\n",lines);}
        static void Toggle(string key,int defaultValue){PlayerPrefs.SetInt(key,PlayerPrefs.GetInt(key,defaultValue)==0?1:0);PlayerPrefs.Save();}
        public static void CycleText(){PlayerPrefs.SetInt("Euphoria.InterfaceText",(TextLevel+1)%3);PlayerPrefs.Save();}
        public static void ToggleGuides()=>Toggle("Euphoria.InterfaceGuides",1);
        public static void ToggleObjective()=>Toggle("Euphoria.PersistentObjective",0);
        public static void ToggleMotion()=>Toggle("Euphoria.InterfaceReducedMotion",0);
    }
}
