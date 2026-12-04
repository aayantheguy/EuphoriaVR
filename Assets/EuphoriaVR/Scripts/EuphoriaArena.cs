using UnityEngine;
namespace EuphoriaVR {
    public static class EuphoriaArena {
        static void Box(Transform parent,string name,Vector3 pos,Vector3 size,Color color,float rx,float ry,float mass){
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(pos,Quaternion.Euler(rx,ry,0));go.transform.localScale=size;
            var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetColor("_BaseColor",color);go.GetComponent<Renderer>().SetPropertyBlock(block);
            if(mass>0){var rb=go.AddComponent<Rigidbody>();rb.mass=mass;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;rb.maxDepenetrationVelocity=2;}
        }
        public static void Build(Transform parent){
            Transform existingFloor=null;foreach(Transform child in parent){if(child.name=="Foundation"&&child.gameObject.activeSelf){existingFloor=child;break;}}
            if(!existingFloor || !existingFloor.gameObject.activeSelf) Box(parent,"Foundation",new Vector3(0.00000f,-0.13000f,3.00000f),new Vector3(16.00000f,0.26000f,16.00000f),new Color(0.38431f,0.42353f,0.45882f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Side wall",new Vector3(-7.90000f,1.50000f,3.00000f),new Vector3(0.20000f,3.00000f,16.00000f),new Color(0.22353f,0.26667f,0.30588f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Side wall",new Vector3(7.90000f,1.50000f,3.00000f),new Vector3(0.20000f,3.00000f,16.00000f),new Color(0.22353f,0.26667f,0.30588f),0.00000f,0.00000f,0.00000f);
            Box(parent,"End wall",new Vector3(0.00000f,1.50000f,-4.90000f),new Vector3(16.00000f,3.00000f,0.20000f),new Color(0.22353f,0.26667f,0.30588f),0.00000f,0.00000f,0.00000f);
            Box(parent,"End wall",new Vector3(0.00000f,1.50000f,10.90000f),new Vector3(16.00000f,3.00000f,0.20000f),new Color(0.22353f,0.26667f,0.30588f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Training mat",new Vector3(0.00000f,0.03500f,2.00000f),new Vector3(5.00000f,0.07000f,5.00000f),new Color(0.28235f,0.43137f,0.47451f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Mat border",new Vector3(-2.55000f,0.04000f,2.00000f),new Vector3(0.10000f,0.08000f,5.20000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Mat border",new Vector3(2.55000f,0.04000f,2.00000f),new Vector3(0.10000f,0.08000f,5.20000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Mat border",new Vector3(0.00000f,0.04000f,-0.55000f),new Vector3(5.20000f,0.08000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Mat border",new Vector3(0.00000f,0.04000f,4.55000f),new Vector3(5.20000f,0.08000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair 0",new Vector3(-5.00000f,0.10000f,3.00000f),new Vector3(2.00000f,0.20000f,0.40000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair 1",new Vector3(-5.00000f,0.20000f,3.40000f),new Vector3(2.00000f,0.40000f,0.40000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair 2",new Vector3(-5.00000f,0.30000f,3.80000f),new Vector3(2.00000f,0.60000f,0.40000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair 3",new Vector3(-5.00000f,0.40000f,4.20000f),new Vector3(2.00000f,0.80000f,0.40000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair 4",new Vector3(-5.00000f,0.50000f,4.60000f),new Vector3(2.00000f,1.00000f,0.40000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair 5",new Vector3(-5.00000f,0.60000f,5.00000f),new Vector3(2.00000f,1.20000f,0.40000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Upper landing",new Vector3(-5.00000f,0.60000f,6.30000f),new Vector3(2.00000f,1.20000f,2.20000f),new Color(0.52941f,0.57647f,0.60784f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-6.05000f,0.65000f,3.00000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-6.05000f,1.25000f,4.20000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-6.05000f,1.65000f,5.00000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-6.05000f,1.65000f,7.30000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair rail",new Vector3(-6.05000f,1.60000f,4.00000f),new Vector3(0.10000f,0.10000f,2.60000f),new Color(0.82745f,0.63922f,0.31765f),-26.56500f,0.00000f,0.00000f);
            Box(parent,"Landing rail",new Vector3(-6.05000f,2.10000f,6.30000f),new Vector3(0.10000f,0.10000f,2.30000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-3.95000f,0.65000f,3.00000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-3.95000f,1.25000f,4.20000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-3.95000f,1.65000f,5.00000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Rail upright",new Vector3(-3.95000f,1.65000f,7.30000f),new Vector3(0.10000f,0.90000f,0.10000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Stair rail",new Vector3(-3.95000f,1.60000f,4.00000f),new Vector3(0.10000f,0.10000f,2.60000f),new Color(0.82745f,0.63922f,0.31765f),-26.56500f,0.00000f,0.00000f);
            Box(parent,"Landing rail",new Vector3(-3.95000f,2.10000f,6.30000f),new Vector3(0.10000f,0.10000f,2.30000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Incline ramp",new Vector3(4.80000f,0.46000f,5.80000f),new Vector3(2.10000f,0.18000f,3.40000f),new Color(0.47059f,0.52941f,0.57255f),-16.00000f,0.00000f,0.00000f);
            Box(parent,"Ramp deck",new Vector3(4.80000f,0.45000f,8.05000f),new Vector3(2.10000f,0.90000f,1.50000f),new Color(0.47059f,0.52941f,0.57255f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Platform guard",new Vector3(3.80000f,1.36000f,8.05000f),new Vector3(0.10000f,0.90000f,1.50000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Platform guard",new Vector3(5.80000f,1.36000f,8.05000f),new Vector3(0.10000f,0.90000f,1.50000f),new Color(0.82745f,0.63922f,0.31765f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Padded wall",new Vector3(0.00000f,1.15000f,9.70000f),new Vector3(5.00000f,2.30000f,0.40000f),new Color(0.21961f,0.34902f,0.41176f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Movable crate",new Vector3(4.70000f,0.32000f,0.00000f),new Vector3(0.62000f,0.62000f,0.62000f),new Color(0.64706f,0.48627f,0.31373f),0.00000f,0.00000f,8.00000f);
            Box(parent,"Movable crate",new Vector3(5.55000f,0.32000f,0.00000f),new Vector3(0.62000f,0.62000f,0.62000f),new Color(0.64706f,0.48627f,0.31373f),0.00000f,0.00000f,8.00000f);
            Box(parent,"Movable crate",new Vector3(6.40000f,0.32000f,0.00000f),new Vector3(0.62000f,0.62000f,0.62000f),new Color(0.64706f,0.48627f,0.31373f),0.00000f,0.00000f,8.00000f);
            Box(parent,"Foam block",new Vector3(-4.80000f,0.30000f,-1.50000f),new Vector3(0.70000f,0.60000f,0.70000f),new Color(0.34510f,0.49412f,0.52549f),0.00000f,0.00000f,3.00000f);
            Box(parent,"Foam block",new Vector3(-3.90000f,0.30000f,-1.50000f),new Vector3(0.70000f,0.60000f,0.70000f),new Color(0.34510f,0.49412f,0.52549f),0.00000f,0.00000f,3.00000f);
            Box(parent,"Bench",new Vector3(-5.00000f,0.55000f,-0.20000f),new Vector3(2.50000f,0.16000f,0.65000f),new Color(0.32549f,0.38824f,0.44314f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Bench leg",new Vector3(-6.00000f,0.27000f,-0.20000f),new Vector3(0.16000f,0.54000f,0.55000f),new Color(0.32549f,0.38824f,0.44314f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Bench leg",new Vector3(-4.00000f,0.27000f,-0.20000f),new Vector3(0.16000f,0.54000f,0.55000f),new Color(0.32549f,0.38824f,0.44314f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Overhead light strip",new Vector3(-5.50000f,2.92000f,3.00000f),new Vector3(0.18000f,0.06000f,4.00000f),new Color(0.85098f,0.90196f,0.90980f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Overhead light strip",new Vector3(0.00000f,2.92000f,3.00000f),new Vector3(0.18000f,0.06000f,4.00000f),new Color(0.85098f,0.90196f,0.90980f),0.00000f,0.00000f,0.00000f);
            Box(parent,"Overhead light strip",new Vector3(5.50000f,2.92000f,3.00000f),new Vector3(0.18000f,0.06000f,4.00000f),new Color(0.85098f,0.90196f,0.90980f),0.00000f,0.00000f,0.00000f);
        }
    }
}
