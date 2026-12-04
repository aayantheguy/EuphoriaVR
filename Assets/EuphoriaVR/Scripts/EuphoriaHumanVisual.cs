using UnityEngine;
namespace EuphoriaVR {
    // Original procedural mannequin, not a scanned or skinned human asset.
    public static class EuphoriaHumanVisual {
        static void Piece(Transform rig,string body,string name,Vector3 world,Vector3 size,Color color,Vector3 euler){
            var bone=rig.Find(body);if(!bone)return;
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.layer=EuphoriaRig.BodyLayer;
            var c=go.GetComponent<Collider>();c.enabled=false;Object.Destroy(c);
            go.transform.SetParent(bone,false);go.transform.SetPositionAndRotation(world,Quaternion.Euler(euler));go.transform.localScale=size;
            var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetColor("_BaseColor",color);go.GetComponent<Renderer>().SetPropertyBlock(block);
        }
        public static void Build(Transform rig,Vector3 feet){
            foreach(Transform b in rig){var visual=b.Find("Visual");if(visual)visual.gameObject.SetActive(false);}
            Piece(rig,"Pelvis","Waist / trousers",feet+new Vector3(0.00000f,0.99000f,0.00000f),new Vector3(0.35000f,0.28000f,0.25000f),new Color(0.20392f,0.24314f,0.28627f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Chest","Shirt torso",feet+new Vector3(0.00000f,1.28000f,0.00000f),new Vector3(0.40000f,0.45000f,0.26000f),new Color(0.26667f,0.34118f,0.38039f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Chest","Shoulder line",feet+new Vector3(0.00000f,1.41000f,0.00000f),new Vector3(0.44000f,0.16000f,0.25000f),new Color(0.26667f,0.34118f,0.38039f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Chest","Collar",feet+new Vector3(0.00000f,1.48000f,0.00500f),new Vector3(0.19000f,0.09500f,0.18000f),new Color(0.39608f,0.47451f,0.51373f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Neck",feet+new Vector3(0.00000f,1.50000f,0.00000f),new Vector3(0.11500f,0.16000f,0.12000f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Head",feet+new Vector3(0.00000f,1.65000f,0.00800f),new Vector3(0.20500f,0.25500f,0.21000f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Jaw",feet+new Vector3(0.00000f,1.58500f,0.03500f),new Vector3(0.16000f,0.13000f,0.15000f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Hair",feet+new Vector3(0.00000f,1.73500f,-0.01300f),new Vector3(0.21000f,0.11000f,0.20500f),new Color(0.18824f,0.16471f,0.15686f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Nose",feet+new Vector3(0.00000f,1.65400f,0.11800f),new Vector3(0.03700f,0.05700f,0.04500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Mouth",feet+new Vector3(0.00000f,1.60100f,0.11200f),new Vector3(0.06600f,0.01200f,0.01300f),new Color(0.50196f,0.31373f,0.26667f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Ear",feet+new Vector3(-0.10400f,1.65000f,0.00000f),new Vector3(0.04300f,0.06900f,0.04000f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Eye white",feet+new Vector3(-0.04300f,1.67500f,0.10200f),new Vector3(0.04600f,0.02100f,0.01500f),new Color(0.85098f,0.82353f,0.78431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Iris",feet+new Vector3(-0.04300f,1.67500f,0.11100f),new Vector3(0.01500f,0.01700f,0.00800f),new Color(0.20392f,0.16863f,0.14118f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Brow",feet+new Vector3(-0.04300f,1.69600f,0.10300f),new Vector3(0.05100f,0.01200f,0.01200f),new Color(0.18824f,0.16471f,0.15686f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Left Upper Arm","Sleeve",feet+new Vector3(-0.24700f,1.32000f,0.00000f),new Vector3(0.15000f,0.24000f,0.15000f),new Color(0.26667f,0.34118f,0.38039f),new Vector3(0.00000f,0.00000f,-27.00000f));
            Piece(rig,"Left Upper Arm","Upper arm",feet+new Vector3(-0.30400f,1.21000f,0.00000f),new Vector3(0.11500f,0.18000f,0.11500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,-27.00000f));
            Piece(rig,"Left Forearm","Forearm",feet+new Vector3(-0.34500f,1.03500f,0.01400f),new Vector3(0.11500f,0.27500f,0.11200f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(-6.00000f,0.00000f,-7.00000f));
            Piece(rig,"Left Hand","Palm",feet+new Vector3(-0.36000f,0.83500f,0.03500f),new Vector3(0.09500f,0.15000f,0.07500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(-7.00000f,0.00000f,0.00000f));
            Piece(rig,"Left Hand","Thumb",feet+new Vector3(-0.31500f,0.85500f,0.06000f),new Vector3(0.04000f,0.07300f,0.04500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,25.00000f));
            Piece(rig,"Left Thigh","Trouser thigh",feet+new Vector3(-0.12000f,0.75000f,0.00800f),new Vector3(0.18400f,0.48000f,0.19000f),new Color(0.20392f,0.24314f,0.28627f),new Vector3(0.00000f,0.00000f,-3.00000f));
            Piece(rig,"Left Shin","Trouser calf",feet+new Vector3(-0.13500f,0.31500f,0.00700f),new Vector3(0.15000f,0.45000f,0.14500f),new Color(0.20392f,0.24314f,0.28627f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Left Foot","Shoe",feet+new Vector3(-0.14000f,0.07900f,0.09000f),new Vector3(0.14500f,0.13000f,0.25500f),new Color(0.14510f,0.16863f,0.19608f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Left Foot","Sole",feet+new Vector3(-0.14000f,0.03500f,0.09000f),new Vector3(0.15000f,0.05500f,0.26000f),new Color(0.38431f,0.40392f,0.41569f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Ear",feet+new Vector3(0.10400f,1.65000f,0.00000f),new Vector3(0.04300f,0.06900f,0.04000f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Eye white",feet+new Vector3(0.04300f,1.67500f,0.10200f),new Vector3(0.04600f,0.02100f,0.01500f),new Color(0.85098f,0.82353f,0.78431f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Iris",feet+new Vector3(0.04300f,1.67500f,0.11100f),new Vector3(0.01500f,0.01700f,0.00800f),new Color(0.20392f,0.16863f,0.14118f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Head","Brow",feet+new Vector3(0.04300f,1.69600f,0.10300f),new Vector3(0.05100f,0.01200f,0.01200f),new Color(0.18824f,0.16471f,0.15686f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Right Upper Arm","Sleeve",feet+new Vector3(0.24700f,1.32000f,0.00000f),new Vector3(0.15000f,0.24000f,0.15000f),new Color(0.26667f,0.34118f,0.38039f),new Vector3(0.00000f,0.00000f,27.00000f));
            Piece(rig,"Right Upper Arm","Upper arm",feet+new Vector3(0.30400f,1.21000f,0.00000f),new Vector3(0.11500f,0.18000f,0.11500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,27.00000f));
            Piece(rig,"Right Forearm","Forearm",feet+new Vector3(0.34500f,1.03500f,0.01400f),new Vector3(0.11500f,0.27500f,0.11200f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(-6.00000f,0.00000f,7.00000f));
            Piece(rig,"Right Hand","Palm",feet+new Vector3(0.36000f,0.83500f,0.03500f),new Vector3(0.09500f,0.15000f,0.07500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(-7.00000f,0.00000f,0.00000f));
            Piece(rig,"Right Hand","Thumb",feet+new Vector3(0.31500f,0.85500f,0.06000f),new Vector3(0.04000f,0.07300f,0.04500f),new Color(0.72549f,0.50980f,0.38431f),new Vector3(0.00000f,0.00000f,-25.00000f));
            Piece(rig,"Right Thigh","Trouser thigh",feet+new Vector3(0.12000f,0.75000f,0.00800f),new Vector3(0.18400f,0.48000f,0.19000f),new Color(0.20392f,0.24314f,0.28627f),new Vector3(0.00000f,0.00000f,3.00000f));
            Piece(rig,"Right Shin","Trouser calf",feet+new Vector3(0.13500f,0.31500f,0.00700f),new Vector3(0.15000f,0.45000f,0.14500f),new Color(0.20392f,0.24314f,0.28627f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Right Foot","Shoe",feet+new Vector3(0.14000f,0.07900f,0.09000f),new Vector3(0.14500f,0.13000f,0.25500f),new Color(0.14510f,0.16863f,0.19608f),new Vector3(0.00000f,0.00000f,0.00000f));
            Piece(rig,"Right Foot","Sole",feet+new Vector3(0.14000f,0.03500f,0.09000f),new Vector3(0.15000f,0.05500f,0.26000f),new Color(0.38431f,0.40392f,0.41569f),new Vector3(0.00000f,0.00000f,0.00000f));
        }
    }
}
