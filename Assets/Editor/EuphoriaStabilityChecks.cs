using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;

public static class EuphoriaStabilityChecks {
    static void Require(bool ok,string reason){if(!ok)throw new BuildFailedException("Stability smoke check: "+reason);}
    [MenuItem("Tools/Euphoria VR/Run stability smoke checks")]
    public static void Run(){
        Require(!EditorApplication.isPlayingOrWillChangePlaymode,"Run the editor smoke check outside Play Mode.");
        var root=new GameObject("Temporary environmental physics smoke check");var hold=new GameObject("Temporary grip owners");
        try{
            var world=root.AddComponent<CampaignWorld>();var env=root.AddComponent<CampaignEnvironmentPhysics>();env.Setup(world);
            var crate=new GameObject("Crate");crate.transform.SetParent(root.transform,false);
            Require(CampaignEnvironmentPhysics.ProfileFor("cross_braced_crate",out var profile),"Missing crate profile");
            env.RegisterLoose(crate,"cross_braced_crate",Vector3.one*.5f,profile,0);
            var prop=crate.GetComponent<CampaignPhysicalProp>();var rb=crate.GetComponent<Rigidbody>();
            Require(prop&&rb&&crate.GetComponents<Collider>().Length==1&&Mathf.Abs(rb.mass-5.5f)<.001f,"Crate rigidbody and collision");
            env.RegisterLoose(crate,"cross_braced_crate",Vector3.one*.5f,profile,0);
            Require(crate.GetComponents<CampaignPhysicalProp>().Length==1&&crate.GetComponents<Rigidbody>().Length==1,"Duplicate registration guard");
            var a=hold.AddComponent<EuphoriaGrab>();var second=new GameObject("Second grip");second.transform.SetParent(hold.transform,false);var b=second.AddComponent<EuphoriaGrab>();
            prop.BeginHold(a);prop.BeginHold(b);Require(prop.Held,"Two hand ownership");prop.EndHold(a);Require(prop.Held,"Releasing first hand preserves second");prop.EndHold(b);Require(!prop.Held,"Both grips released");
            // The edit-mode physics scene need not advance the solver. When Sleep is available, verify the state transition.
            rb.Sleep();prop.SuspendDistant();if(prop.DistanceDormant){Require(rb.isKinematic,"Dormant body");prop.Wake();Require(!rb.isKinematic&&!prop.DistanceDormant,"Wake restores dynamics");}else Debug.Log("Stability smoke: solver sleep transition requires Play Mode.");
            var chair=new GameObject("Chair");chair.transform.SetParent(root.transform,false);Require(CampaignEnvironmentPhysics.ProfileFor("spindle_back_chair",out var seat),"Chair profile");env.RegisterLoose(chair,"spindle_back_chair",new Vector3(.45f,.90f,.46f),seat,0);
            Require(chair.GetComponents<BoxCollider>().Length==8,"Chair compound seat, legs and back");
            Require(CampaignWaistEquipment.InsertionZone(new Vector3(0,.12f,0),1)&&!CampaignWaistEquipment.InsertionZone(new Vector3(.25f,0,0),1),"Storage zone");
            Require(!CampaignPhysicalProp.SupportsBrace(rb),"Small crate must not be treated as a fixed wall");
        }finally{Object.DestroyImmediate(hold);Object.DestroyImmediate(root);}
        Require(Mathf.Abs(CampaignInterfaceStyle.OpeningScale(0,true)-1)<.001f&&Mathf.Abs(CampaignInterfaceStyle.OpeningScale(1,false)-1)<.001f,"Menu motion endpoints");
        Require(CampaignInterfaceStyle.WrapLines("A\nB",10)=="A\nB","Interface multiline preservation");
        Debug.Log("Euphoria editor stability smoke checks PASS (not a headset or physics simulation test).");
    }
}
