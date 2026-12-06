using System;
using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // Grid is baked from the actual phase-specific building/prop collider footprints.
    // Four-neighbor paths cannot cut diagonally across corners. Live capsules veto blocked edges.
    public sealed class FrontierNavigation {
        [Serializable] sealed class Data {public int x,z,w,h;public string[] rows1,rows2,edges1,edges2;public int[] destinations1,destinations2;}
        readonly Data data;readonly string[] rows,edges;readonly int[] destinations;
        readonly float[] costs;readonly int[] previous;readonly bool[] closed;
        readonly List<int> heap=new();readonly List<float> priorities=new();
        public FrontierNavigation(int phase){
            var file=Resources.Load<TextAsset>("FrontierNavigation");if(!file)throw new InvalidOperationException("Frontier navigation grid missing");
            data=JsonUtility.FromJson<Data>(file.text);rows=phase==2?data.rows2:data.rows1;edges=phase==2?data.edges2:data.edges1;destinations=phase==2?data.destinations2:data.destinations1;
            if(rows==null||rows.Length!=data.h||edges==null||edges.Length!=data.h||destinations==null||destinations.Length<20)throw new InvalidOperationException("Invalid frontier navigation grid");
            costs=new float[data.w*data.h];previous=new int[costs.Length];closed=new bool[costs.Length];
        }
        bool Open(int x,int z)=>x>=0&&z>=0&&x<data.w&&z<data.h&&rows[z][x]=='.';
        public Vector3 Point(int k)=>new Vector3(data.x+k%data.w,0,data.z+k/data.w);
        int Nearest(Vector3 p){
            int x=Mathf.RoundToInt(p.x-data.x),z=Mathf.RoundToInt(p.z-data.z),best=-1;float dist=100;
            for(int dz=-4;dz<=4;dz++)for(int dx=-4;dx<=4;dx++){int a=x+dx,b=z+dz;if(!Open(a,b))continue;int k=b*data.w+a;float q=(Point(k)-new Vector3(p.x,0,p.z)).sqrMagnitude;if(q<dist){dist=q;best=k;}}
            return best;
        }
        void Push(int node,float score){
            int i=heap.Count;heap.Add(node);priorities.Add(score);
            while(i>0){int p=(i-1)/2;if(priorities[p]<=score)break;heap[i]=heap[p];priorities[i]=priorities[p];i=p;}heap[i]=node;priorities[i]=score;
        }
        int Pop(){
            int result=heap[0],n=heap.Count-1,node=heap[n];float score=priorities[n];heap.RemoveAt(n);priorities.RemoveAt(n);
            if(n==0)return result;int i=0;
            while(i*2+1<n){int c=i*2+1;if(c+1<n&&priorities[c+1]<priorities[c])c++;if(priorities[c]>=score)break;heap[i]=heap[c];priorities[i]=priorities[c];i=c;}heap[i]=node;priorities[i]=score;return result;
        }
        float Heuristic(int a,int b)=>Mathf.Abs(a%data.w-b%data.w)+Mathf.Abs(a/data.w-b/data.w);
        public bool Plan(Vector3 origin,int previousDestination,System.Random rng,List<Vector3> route,out int destination){
            route.Clear();destination=-1;int start=Nearest(origin);if(start<0)return false;
            // Independent choices bias toward a new, moderately distant destination rather than ping-ponging.
            float best=-1;for(int i=0;i<8;i++){int candidate=destinations[rng.Next(destinations.Length)];if(candidate==previousDestination)continue;
                float dist=Heuristic(start,candidate);float score=(dist>=8&&dist<=48?2f:0f)+(float)rng.NextDouble();if(score>best){best=score;destination=candidate;}}
            if(destination<0||destination==start)return false;
            int targetCopy=destination;
            for(int i=0;i<costs.Length;i++){costs[i]=float.PositiveInfinity;previous[i]=-1;closed[i]=false;}heap.Clear();priorities.Clear();costs[start]=0;Push(start,Heuristic(start,destination));
            int explored=0;while(heap.Count>0&&explored<costs.Length){int n=Pop();if(closed[n])continue;closed[n]=true;explored++;if(n==destination)break;int x=n%data.w,z=n/data.w;
                char e=edges[z][x];int mask=e<='9'?e-'0':e-'a'+10;
                if((mask&1)!=0)Visit(x+1,z,n);if((mask&2)!=0)Visit(x-1,z,n);if((mask&4)!=0)Visit(x,z+1,n);if((mask&8)!=0)Visit(x,z-1,n);}
            if(!closed[destination])return false;int at=destination;
            while(at!=start&&at>=0){route.Add(Point(at));at=previous[at];}route.Add(Point(start));route.Reverse();return route.Count>1;
            void Visit(int x,int z,int from){if(!Open(x,z))return;int k=z*data.w+x;if(closed[k])return;float cost=costs[from]+1;if(cost>=costs[k])return;costs[k]=cost;previous[k]=from;Push(k,cost+Heuristic(k,targetCopy));}
        }
    }
}
