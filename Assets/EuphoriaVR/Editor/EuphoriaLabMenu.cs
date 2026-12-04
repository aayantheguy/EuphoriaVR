#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace EuphoriaVR {
    public static class EuphoriaLabMenu {
        [MenuItem("Tools/Euphoria VR/Add Desktop Physics Lab")]
        static void AddLab(){
            if(Object.FindAnyObjectByType<EuphoriaLab>()!=null){Debug.LogWarning("An Euphoria Lab already exists in this scene.");return;}
            var go=new GameObject("Euphoria Lab");
            Undo.RegisterCreatedObjectUndo(go,"Add Euphoria Lab");
            var lab=Undo.AddComponent<EuphoriaLab>(go);
            lab.desktopTest=true;lab.createFloor=true;
            var cam=Camera.main;
            if(cam){Undo.RecordObject(cam.transform,"Frame Euphoria Lab");cam.transform.position=new Vector3(2.8f,2.2f,-2);cam.transform.LookAt(lab.npcFeet+Vector3.up*.9f);}
            Selection.activeGameObject=go;
            Debug.Log("Euphoria desktop lab ready. Press Play; use the test panel. Use an empty scene for best results.");
        }
    }
}
#endif
