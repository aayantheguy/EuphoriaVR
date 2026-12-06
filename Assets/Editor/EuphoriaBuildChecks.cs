using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class EuphoriaBuildChecks {
    static void Require(bool condition,string message){if(!condition)throw new BuildFailedException("Euphoria preflight: "+message);}
    [MenuItem("Tools/Euphoria VR/Run build checks")]
    public static void Run(){
        Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/QuestLab.unity")!=null,"Quest scene missing");
        Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/ChapterOne.unity")!=null,"Campaign scene missing");
        Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/TitleScreen.unity")!=null,"Title screen scene missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignFade.shader")!=null,"Campaign fade shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignSurface.shader")!=null,"Campaign surface shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignContact.shader")!=null,"Campaign contact shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignMenu.shader")!=null,"Campaign menu shader missing");
        foreach(string name in new[]{"CampaignFade","CampaignSurface","CampaignContact","CampaignMenu","CampaignDialogue"}){
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/"+name+".shader");
            Require(shader&&!ShaderUtil.ShaderHasError(shader),"Shader import errors: "+name);
        }
        var left=EuphoriaQuestPlayer.GripToHand(UnityEngine.XR.XRNode.LeftHand);
        var right=EuphoriaQuestPlayer.GripToHand(UnityEngine.XR.XRNode.RightHand);
        Require(Vector3.Dot(left*Vector3.down,Vector3.right)>.999f&&Vector3.Dot(right*Vector3.down,Vector3.left)>.999f,"Mirrored palm orientation");
        Require(Vector3.Dot(left*Vector3.right,Vector3.forward)>.999f&&Vector3.Dot(right*Vector3.left,Vector3.forward)>.999f,"Thumb toward index end of grip");
        Require(Vector3.Dot(left*Vector3.forward,Vector3.down)>.999f&&Vector3.Dot(right*Vector3.forward,Vector3.down)>.999f,"Hand forward basis");
        var prop=new GameObject("Mission prop preflight");var mount=new GameObject("Mount");var holderObject=new GameObject("Holder");
        try{
            var body=prop.AddComponent<Rigidbody>();var collider=prop.AddComponent<BoxCollider>();var grip=prop.AddComponent<CampaignPencilGrip>();var holder=holderObject.AddComponent<EuphoriaGrab>();grip.Purse=true;
            grip.MountOn(mount.transform,new Vector3(.1f,0,0));Require(body.isKinematic&&!grip.Detached,"Initial purse mount");
            grip.Attach(holder);Require(grip.IsHeldBy(holder)&&grip.Detached&&!collider.enabled&&body.isKinematic,"Light prop pickup");
            grip.Detach(holder);Require(!grip.IsHeldBy(holder)&&collider.enabled&&!body.isKinematic,"Light prop release");
            grip.Stow(mount.transform,Vector3.zero);Require(grip.Stowed&&body.isKinematic,"Purse belt stow");
        }finally{Object.DestroyImmediate(prop);Object.DestroyImmediate(mount);Object.DestroyImmediate(holderObject);}
        Require(Vector3.Dot(Quaternion.Euler(-90,0,0)*Vector3.down,Vector3.forward)>.999f,"Approved graphite points toward the physical writing tip");
        Require(CampaignWriting.TryPaperUV(Vector3.zero,out var uv)&&Vector2.Distance(uv,new Vector2(.5f,.5f))<.001f,"Paper centre UV");
        Require(!CampaignWriting.TryPaperUV(new Vector3(.4f,0,0),out _),"Paper edge rejection");
        foreach(string role in new[]{"Rider","Clerk","Stranger","Deputy"}){var cast=CampaignCastMesh.Load(role);Require(cast.vertices.Length>10000&&cast.triangles.Length>30000,"Approved cast missing geometry: "+role);}
        var mesh=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/EuphoriaVR/Resources/EuphoriaHuman.bytes");
        Require(mesh!=null&&mesh.bytes.Length>16,"Human mesh missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/EuphoriaVR/Resources/EuphoriaSurface.shader")!=null,"Surface shader missing");
        Require(EuphoriaRig.LegIndex("Left Thigh")==0&&EuphoriaRig.LegIndex("Right Shin")==1&&EuphoriaRig.LegIndex("Chest")==-1,"Leg classification");
        Require(CampaignOpponent.StrikePose(.20f)<-.25f&&CampaignOpponent.StrikePose(.45f)>.95f&&Mathf.Abs(CampaignOpponent.StrikePose(.91f))<.001f,"Strike wind-up, extension and recovery");
        Require(EuphoriaCondition.PunchSeverity(5f,4f)>EuphoriaCondition.PunchSeverity(1.5f,.4f)&&EuphoriaCondition.PunchSeverity(99f,99f)<=.23f,"Punch response curve");
        var go=new GameObject("Temporary grip preflight");
        try{
            var rig=go.AddComponent<EuphoriaRig>();
            rig.BeginGrab(0);Require(!rig.SingleLegGrip,"Single grip activates compliance");
            rig.BeginGrab(1);Require(!rig.SingleLegGrip,"Mixed legs activate compliance");
            rig.EndGrab(1);rig.BeginGrab(0);Require(rig.LegCaptured(0)&&!rig.LegCaptured(1)&&rig.GrabCount==2,"Same-leg grip registration");
            rig.EndGrab(0);Require(!rig.SingleLegGrip&&rig.GrabCount==1,"Release leaves capture active");
            rig.EndGrab(0);Require(rig.GrabCount==0,"Grip count not cleared");
        }finally{Object.DestroyImmediate(go);}
        Require(CampaignApprovedFurniture.ValidateGeometry()==1056,"Approved furniture triangle count");
        Require(CampaignDialogue.Wrap("one two three",7)=="one two\nthree","Dialogue wrapping");
        Require(EuphoriaCondition.PunchSeverity(99f,99f)<=.151f,"Punch damage cap");
        var horse=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/EuphoriaVR/Resources/WesternMaterials/HorseCoatV2.asset");
        Require(horse&&horse.vertexCount>500&&horse.vertexCount<50000,"Connected horse asset missing or over budget");
        Require(horse.uv.Length==horse.vertexCount&&horse.boneWeights.Length==horse.vertexCount&&horse.bindposes.Length==3&&horse.blendShapeCount==1,"Horse UV / skin / breathing data");
        foreach(var w in horse.boneWeights)Require(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)<.001f,"Horse weight normalization");
        int[] triangles=horse.triangles;
        var edgeCounts=new System.Collections.Generic.Dictionary<(int,int),int>();
        void Edge(int a,int b){var key=(System.Math.Min(a,b),System.Math.Max(a,b));edgeCounts.TryGetValue(key,out int count);edgeCounts[key]=count+1;}
        for(int i=0;i<triangles.Length;i+=3){
            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
            Require(a>=0&&b>=0&&c>=0&&a<horse.vertexCount&&b<horse.vertexCount&&c<horse.vertexCount&&a!=b&&a!=c&&b!=c,"Horse triangle index");
            Edge(a,b);Edge(b,c);Edge(c,a);
        }
        foreach(int count in edgeCounts.Values)Require(count==2,"Horse coat boundary or nonmanifold edge");
        Debug.Log("Euphoria preflight PASS: shader imports, resources, mission prop ownership and grip bookkeeping. Runtime tests still required.");
    }
}
