using UnityEngine;
namespace EuphoriaVR {
    // Bright, flat-floor training gym. All stations remain within the existing locomotion bounds.
    public static class EuphoriaArena {
        static void Paint(Renderer renderer,Color color){if(!renderer)return;var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetColor("_BaseColor",color);renderer.SetPropertyBlock(block);}
        static void Box(Transform parent,string name,Vector3 pos,Vector3 size,Color color,float mass,bool solid,float yaw){
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));go.transform.localScale=size;
            Paint(go.GetComponent<Renderer>(),color);var collider=go.GetComponent<Collider>();if(collider&&!solid){collider.enabled=false;Object.Destroy(collider);}
            if(mass>0){var rb=go.AddComponent<Rigidbody>();rb.mass=mass;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;rb.maxDepenetrationVelocity=2;}
        }
        public static void Build(Transform parent){
            Transform floor=null;foreach(Transform child in parent){if(child.name=="Foundation"&&child.gameObject.activeSelf){floor=child;break;}}
            if(floor)Paint(floor.GetComponent<Renderer>(),new Color(0.8f,0.84f,0.87f));else Box(parent,"Foundation",new Vector3(0f,-0.13f,3f),new Vector3(16f,0.26f,16f),new Color(0.8f,0.84f,0.87f),0,true,0);
            Box(parent,"Gym wall",new Vector3(-7.9f,1.7f,3f),new Vector3(0.2f,3.4f,16f),new Color(0.77f,0.82f,0.87f),0f,true,0f);
            Box(parent,"Lower wall padding",new Vector3(-7.742f,0.65f,3f),new Vector3(0.15f,1.3f,15.6f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Gym wall",new Vector3(7.9f,1.7f,3f),new Vector3(0.2f,3.4f,16f),new Color(0.77f,0.82f,0.87f),0f,true,0f);
            Box(parent,"Lower wall padding",new Vector3(7.742f,0.65f,3f),new Vector3(0.15f,1.3f,15.6f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Gym end wall",new Vector3(0f,1.7f,-4.9f),new Vector3(16f,3.4f,0.2f),new Color(0.77f,0.82f,0.87f),0f,true,0f);
            Box(parent,"Lower wall padding",new Vector3(0f,0.65f,-4.74f),new Vector3(15.5f,1.3f,0.14f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Gym end wall",new Vector3(0f,1.7f,10.9f),new Vector3(16f,3.4f,0.2f),new Color(0.77f,0.82f,0.87f),0f,true,0f);
            Box(parent,"Lower wall padding",new Vector3(0f,0.65f,10.74f),new Vector3(15.5f,1.3f,0.14f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Wrestling mat",new Vector3(0f,0.035f,2f),new Vector3(6.5f,0.07f,6.2f),new Color(0.27f,0.65f,0.7f),0f,true,0f);
            Box(parent,"Mat stripe",new Vector3(-3.16f,0.071f,2f),new Vector3(0.1f,0.003f,6.1f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Mat stripe",new Vector3(3.16f,0.071f,2f),new Vector3(0.1f,0.003f,6.1f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Mat stripe",new Vector3(0f,0.071f,-1.01f),new Vector3(6.35f,0.003f,0.1f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Mat stripe",new Vector3(0f,0.071f,5.01f),new Vector3(6.35f,0.003f,0.1f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Mat circle",new Vector3(1.55f,0.072f,2f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-90f);
            Box(parent,"Mat circle",new Vector3(1.52022f,0.072f,2.30239f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-101.25f);
            Box(parent,"Mat circle",new Vector3(1.43201f,0.072f,2.59316f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-112.5f);
            Box(parent,"Mat circle",new Vector3(1.28878f,0.072f,2.86113f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-123.75f);
            Box(parent,"Mat circle",new Vector3(1.09602f,0.072f,3.09602f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-135f);
            Box(parent,"Mat circle",new Vector3(0.86113f,0.072f,3.28878f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-146.25f);
            Box(parent,"Mat circle",new Vector3(0.59316f,0.072f,3.43201f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-157.5f);
            Box(parent,"Mat circle",new Vector3(0.30239f,0.072f,3.52022f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-168.75f);
            Box(parent,"Mat circle",new Vector3(0f,0.072f,3.55f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-180f);
            Box(parent,"Mat circle",new Vector3(-0.30239f,0.072f,3.52022f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-191.25f);
            Box(parent,"Mat circle",new Vector3(-0.59316f,0.072f,3.43201f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-202.5f);
            Box(parent,"Mat circle",new Vector3(-0.86113f,0.072f,3.28878f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-213.75f);
            Box(parent,"Mat circle",new Vector3(-1.09602f,0.072f,3.09602f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-225f);
            Box(parent,"Mat circle",new Vector3(-1.28878f,0.072f,2.86113f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-236.25f);
            Box(parent,"Mat circle",new Vector3(-1.43201f,0.072f,2.59316f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-247.5f);
            Box(parent,"Mat circle",new Vector3(-1.52022f,0.072f,2.30239f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-258.75f);
            Box(parent,"Mat circle",new Vector3(-1.55f,0.072f,2f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-270f);
            Box(parent,"Mat circle",new Vector3(-1.52022f,0.072f,1.69761f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-281.25f);
            Box(parent,"Mat circle",new Vector3(-1.43201f,0.072f,1.40684f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-292.5f);
            Box(parent,"Mat circle",new Vector3(-1.28878f,0.072f,1.13887f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-303.75f);
            Box(parent,"Mat circle",new Vector3(-1.09602f,0.072f,0.90398f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-315f);
            Box(parent,"Mat circle",new Vector3(-0.86113f,0.072f,0.71122f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-326.25f);
            Box(parent,"Mat circle",new Vector3(-0.59316f,0.072f,0.56799f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-337.5f);
            Box(parent,"Mat circle",new Vector3(-0.30239f,0.072f,0.47978f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-348.75f);
            Box(parent,"Mat circle",new Vector3(0f,0.072f,0.45f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-360f);
            Box(parent,"Mat circle",new Vector3(0.30239f,0.072f,0.47978f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-371.25f);
            Box(parent,"Mat circle",new Vector3(0.59316f,0.072f,0.56799f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-382.5f);
            Box(parent,"Mat circle",new Vector3(0.86113f,0.072f,0.71122f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-393.75f);
            Box(parent,"Mat circle",new Vector3(1.09602f,0.072f,0.90398f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-405f);
            Box(parent,"Mat circle",new Vector3(1.28878f,0.072f,1.13887f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-416.25f);
            Box(parent,"Mat circle",new Vector3(1.43201f,0.072f,1.40684f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-427.5f);
            Box(parent,"Mat circle",new Vector3(1.52022f,0.072f,1.69761f),new Vector3(0.32f,0.003f,0.045f),new Color(0.93f,0.95f,0.96f),0f,false,-438.75f);
            Box(parent,"Ring mat",new Vector3(0f,0.035f,7.85f),new Vector3(5.6f,0.07f,4f),new Color(0.82f,0.34f,0.32f),0f,true,0f);
            Box(parent,"Padded ring post",new Vector3(-2.65f,0.75f,6.05f),new Vector3(0.24f,1.5f,0.24f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Padded ring post",new Vector3(-2.65f,0.75f,9.65f),new Vector3(0.24f,1.5f,0.24f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Padded ring post",new Vector3(2.65f,0.75f,6.05f),new Vector3(0.24f,1.5f,0.24f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Padded ring post",new Vector3(2.65f,0.75f,9.65f),new Vector3(0.24f,1.5f,0.24f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Ring side rope",new Vector3(-2.65f,0.4f,7.85f),new Vector3(0.065f,0.065f,3.6f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring side rope",new Vector3(2.65f,0.4f,7.85f),new Vector3(0.065f,0.065f,3.6f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring back rope",new Vector3(0f,0.4f,9.65f),new Vector3(5.3f,0.065f,0.065f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring side rope",new Vector3(-2.65f,0.79f,7.85f),new Vector3(0.065f,0.065f,3.6f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring side rope",new Vector3(2.65f,0.79f,7.85f),new Vector3(0.065f,0.065f,3.6f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring back rope",new Vector3(0f,0.79f,9.65f),new Vector3(5.3f,0.065f,0.065f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring side rope",new Vector3(-2.65f,1.18f,7.85f),new Vector3(0.065f,0.065f,3.6f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring side rope",new Vector3(2.65f,1.18f,7.85f),new Vector3(0.065f,0.065f,3.6f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Ring back rope",new Vector3(0f,1.18f,9.65f),new Vector3(5.3f,0.065f,0.065f),new Color(0.93f,0.95f,0.96f),0f,true,0f);
            Box(parent,"Wall impact pad",new Vector3(-7.62f,1.02f,2f),new Vector3(0.26f,1.8f,1.8f),new Color(0.27f,0.65f,0.7f),0f,true,0f);
            Box(parent,"Wall impact pad",new Vector3(-7.62f,1.02f,4.2f),new Vector3(0.26f,1.8f,1.8f),new Color(0.27f,0.65f,0.7f),0f,true,0f);
            Box(parent,"Wall impact pad",new Vector3(-7.62f,1.02f,6.4f),new Vector3(0.26f,1.8f,1.8f),new Color(0.27f,0.65f,0.7f),0f,true,0f);
            Box(parent,"Wall impact pad",new Vector3(-7.62f,1.02f,8.6f),new Vector3(0.26f,1.8f,1.8f),new Color(0.27f,0.65f,0.7f),0f,true,0f);
            Box(parent,"Foam training block",new Vector3(5.4f,0.3f,-1.4f),new Vector3(0.65f,0.6f,0.65f),new Color(0.27f,0.65f,0.7f),3f,true,0f);
            Box(parent,"Soft practice block",new Vector3(6.4f,0.23f,-1.4f),new Vector3(0.55f,0.46f,0.55f),new Color(0.82f,0.34f,0.32f),2f,true,0f);
            Box(parent,"Foam training block",new Vector3(5.4f,0.3f,0.2f),new Vector3(0.65f,0.6f,0.65f),new Color(0.97f,0.73f,0.3f),3f,true,0f);
            Box(parent,"Soft practice block",new Vector3(6.4f,0.23f,0.2f),new Vector3(0.55f,0.46f,0.55f),new Color(0.82f,0.34f,0.32f),2f,true,0f);
            Box(parent,"Foam training block",new Vector3(5.4f,0.3f,1.8f),new Vector3(0.65f,0.6f,0.65f),new Color(0.27f,0.65f,0.7f),3f,true,0f);
            Box(parent,"Soft practice block",new Vector3(6.4f,0.23f,1.8f),new Vector3(0.55f,0.46f,0.55f),new Color(0.82f,0.34f,0.32f),2f,true,0f);
            Box(parent,"Equipment bench",new Vector3(5.9f,0.48f,4.8f),new Vector3(1.5f,0.16f,0.62f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Bench support",new Vector3(5.35f,0.2f,4.8f),new Vector3(0.15f,0.4f,0.52f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Bench support",new Vector3(6.45f,0.2f,4.8f),new Vector3(0.15f,0.4f,0.52f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Equipment bench",new Vector3(5.9f,0.48f,7.1f),new Vector3(1.5f,0.16f,0.62f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Bench support",new Vector3(5.35f,0.2f,7.1f),new Vector3(0.15f,0.4f,0.52f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Bench support",new Vector3(6.45f,0.2f,7.1f),new Vector3(0.15f,0.4f,0.52f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Low foam obstacle",new Vector3(-5.5f,0.19f,-2.9f),new Vector3(1.2f,0.38f,0.75f),new Color(0.97f,0.73f,0.3f),5f,true,0f);
            Box(parent,"Low foam obstacle",new Vector3(-5.5f,0.19f,-1.65f),new Vector3(1.2f,0.38f,0.75f),new Color(0.97f,0.73f,0.3f),5f,true,0f);
            Box(parent,"Equipment shelf",new Vector3(-5.6f,0.95f,10.2f),new Vector3(2.5f,0.1f,0.65f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Equipment shelf",new Vector3(-5.6f,0.42f,10.2f),new Vector3(2.5f,0.1f,0.65f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Shelf support",new Vector3(-6.73f,0.72f,10.2f),new Vector3(0.12f,1.4f,0.65f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Shelf support",new Vector3(-4.47f,0.72f,10.2f),new Vector3(0.12f,1.4f,0.65f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Equipment shelf",new Vector3(5.6f,0.95f,10.2f),new Vector3(2.5f,0.1f,0.65f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Equipment shelf",new Vector3(5.6f,0.42f,10.2f),new Vector3(2.5f,0.1f,0.65f),new Color(0.2f,0.32f,0.43f),0f,true,0f);
            Box(parent,"Shelf support",new Vector3(4.47f,0.72f,10.2f),new Vector3(0.12f,1.4f,0.65f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"Shelf support",new Vector3(6.73f,0.72f,10.2f),new Vector3(0.12f,1.4f,0.65f),new Color(0.39f,0.46f,0.52f),0f,true,0f);
            Box(parent,"High window panel",new Vector3(-5.8f,2.6f,10.77f),new Vector3(2.15f,0.85f,0.05f),new Color(0.61f,0.85f,0.95f),0f,false,0f);
            Box(parent,"High window panel",new Vector3(-2.5f,2.6f,10.77f),new Vector3(2.15f,0.85f,0.05f),new Color(0.61f,0.85f,0.95f),0f,false,0f);
            Box(parent,"High window panel",new Vector3(2.5f,2.6f,10.77f),new Vector3(2.15f,0.85f,0.05f),new Color(0.61f,0.85f,0.95f),0f,false,0f);
            Box(parent,"High window panel",new Vector3(5.8f,2.6f,10.77f),new Vector3(2.15f,0.85f,0.05f),new Color(0.61f,0.85f,0.95f),0f,false,0f);
            Box(parent,"Ceiling light fixture",new Vector3(-5f,3.28f,0f),new Vector3(2.6f,0.06f,0.32f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Ceiling light fixture",new Vector3(-5f,3.28f,6.5f),new Vector3(2.6f,0.06f,0.32f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Ceiling light fixture",new Vector3(0f,3.28f,0f),new Vector3(2.6f,0.06f,0.32f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Ceiling light fixture",new Vector3(0f,3.28f,6.5f),new Vector3(2.6f,0.06f,0.32f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Ceiling light fixture",new Vector3(5f,3.28f,0f),new Vector3(2.6f,0.06f,0.32f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Ceiling light fixture",new Vector3(5f,3.28f,6.5f),new Vector3(2.6f,0.06f,0.32f),new Color(0.93f,0.95f,0.96f),0f,false,0f);
            Box(parent,"Gym entry accent",new Vector3(-5.9f,2.3f,-4.76f),new Vector3(2.9f,0.14f,0.045f),new Color(0.97f,0.73f,0.3f),0f,false,0f);
            Box(parent,"Gym entry accent",new Vector3(5.9f,2.3f,-4.76f),new Vector3(2.9f,0.14f,0.045f),new Color(0.97f,0.73f,0.3f),0f,false,0f);
            Box(parent,"Spawn tool table top",new Vector3(4.35f,0.89f,-2.65f),new Vector3(1.3f,0.12f,0.7f),new Color(0.24f,0.35f,0.45f),0f,true,0f);
            Box(parent,"Spawn tool table leg A",new Vector3(3.82f,0.415f,-2.91f),new Vector3(0.12f,0.83f,0.12f),new Color(0.32f,0.42f,0.5f),0f,true,0f);
            Box(parent,"Spawn tool table leg B",new Vector3(4.88f,0.415f,-2.91f),new Vector3(0.12f,0.83f,0.12f),new Color(0.32f,0.42f,0.5f),0f,true,0f);
            Box(parent,"Spawn tool table leg C",new Vector3(3.82f,0.415f,-2.39f),new Vector3(0.12f,0.83f,0.12f),new Color(0.32f,0.42f,0.5f),0f,true,0f);
            Box(parent,"Spawn tool table leg D",new Vector3(4.88f,0.415f,-2.39f),new Vector3(0.12f,0.83f,0.12f),new Color(0.32f,0.42f,0.5f),0f,true,0f);
        }
    }
}
