using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ParcelDelivery
{
    [Serializable] public class Obstacle { public float x,z,w,d,r; public bool circle,disabled; }
    [Serializable] public class RoomData { public float x,z,y,w,d,roofY; public string name; }
    [Serializable] public class RampData { public float x0,x1,z0,z1; public int low,high,up; }
    [Serializable] public class FloorSet { public Obstacle[] blocks; }
    [Serializable] public class MapData {
        public Obstacle[] obstacles,upperBlocks,bedroomDoors;
        public int[] doorIndices;
        public RoomData home,garageHome,gangBase,villa;
        public RampData[] villaRamps;
        public FloorSet[] villaBlocks,gangFloorBlocks;
        public float villaRise,gangRise;
    }
    [Serializable] public class GraphNode { public float x,z; public int[] edges; }
    [Serializable] public class GraphData { public GraphNode[] nodes; }
    [Serializable] public class ActorState { public string name; public float x,y,z,yaw; }
    [Serializable] public class Checkpoint {
        public int id,cash,homeFloor,gangFloor,villaFloor;
        public string mission,chapter,title,vehicle,goal,action,phase;
        public float[] pos,target;
        public float h;
        public bool mounted,insideVilla,night,villaOwned,villaSoldOld,targetExists;
        public ActorState[] actors;
        public bool[] doors;
        public Vector2 Position => new Vector2(pos[0],pos[1]);
        public Vector2 Target => new Vector2(target[0],target[1]);
    }
    [Serializable] public class CheckpointList { public Checkpoint[] items; }
    [Serializable] public class Cue { public float start,end; public string text; }
    [Serializable] public class VoiceData { public string id; public int role; public float duration; public float[] envelope; public Cue[] cues; }
    [Serializable] public class VoiceList { public VoiceData[] items; }

    public sealed class ParcelWorld : IDisposable
    {
        sealed class NodeSpec {
            public string name; public Matrix4x4 matrix; public bool visible; public int geometry,material;
            public NodeSpec[] children;
        }
        sealed class Batch {
            public int mesh,lod,material; public Vector2 center; public Matrix4x4[] matrices;
            public MaterialPropertyBlock block;
        }
        public readonly GameObject Root;
        public readonly MapData Map;
        public readonly GraphNode[] Graph;
        public readonly Checkpoint[] Checkpoints;
        public readonly Dictionary<string,VoiceData> Voices = new Dictionary<string,VoiceData>();
        readonly Dictionary<string,NodeSpec> models = new Dictionary<string,NodeSpec>();
        readonly Dictionary<Vector2Int,List<int>> grid = new Dictionary<Vector2Int,List<int>>();
        readonly List<Batch> batches = new List<Batch>();
        Mesh[] meshes;
        Material[] materials;
        Transform[] doors = new Transform[4], bedrooms;
        public readonly bool[] DoorOpen = new bool[4];
        bool[] bedroomOpen;
        public string Interior = "";
        public int Floor = 0, Ramp = -1;
        public float ViewDistance = 205;
        Mesh routeMesh;
        GameObject routeObject;
        Material routeMaterial;
        Vector2 lastRoute = new Vector2(float.PositiveInfinity,float.PositiveInfinity);
        Vector2 routeTarget;
        bool routeVisible;

        public ParcelWorld()
        {
            Root = new GameObject("Parcel World");
            Map=ReadJson<MapData>("map"); Graph=ReadJson<GraphData>("graph").nodes;
            Checkpoints=ReadJson<CheckpointList>("checkpoints").items;
            foreach(var v in ReadJson<VoiceList>("voices").items) Voices[v.id]=v;
            LoadBinary();
            BuildGrid();
            string[] names={"HomeDoor","GarageDoor","GangDoor","VillaDoor"};
            for(int i=0;i<4;i++){doors[i]=Find(Root.transform,names[i]);SetDoor(i,false,true);}
            bedrooms=new Transform[Map.bedroomDoors.Length];bedroomOpen=new bool[bedrooms.Length];
            for(int i=0;i<bedrooms.Length;i++){bedrooms[i]=Find(Root.transform,"BedroomDoor"+i);bedroomOpen[i]=true;}
            routeObject=new GameObject("Navigation arrows");routeObject.transform.SetParent(Root.transform,false);
            var filter=routeObject.AddComponent<MeshFilter>();routeMesh=new Mesh(){name="Navigation"};routeMesh.MarkDynamic();filter.sharedMesh=routeMesh;
            var renderer=routeObject.AddComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
            routeMaterial=new Material(Resources.Load<Shader>("Parcel/WorldSurface"));
            routeMaterial.SetColor("_Color",new Color(1,.68f,.2f));routeMaterial.SetColor("_EmissionColor",new Color(.72f,.28f,.04f));renderer.sharedMaterial=routeMaterial;
            routeObject.SetActive(false);
        }
        static T ReadJson<T>(string name) {
            var asset=Resources.Load<TextAsset>("Parcel/"+name);
            if(asset==null)throw new IOException("Missing data: "+name);
            return JsonUtility.FromJson<T>(asset.text);
        }
        static string ReadString(BinaryReader r) { int n=r.ReadInt32();if(n<0||n>10000000)throw new IOException("Invalid string length");return Encoding.UTF8.GetString(r.ReadBytes(n)); }
        static float[] ReadFloats(BinaryReader r) { int n=r.ReadInt32();var a=new float[n];for(int i=0;i<n;i++)a[i]=r.ReadSingle();return a; }
        static Matrix4x4 ReadMatrix(BinaryReader r) {
            Matrix4x4 m=new Matrix4x4();
            for(int c=0;c<4;c++)for(int row=0;row<4;row++) {
                float v=r.ReadSingle();
                m[row,c]=((row==2)^(c==2))?-v:v;
            }
            return m;
        }
        public static Vector3 Point(float x,float y,float z) { return new Vector3(x,y,-z); }
        public static Vector3 Point(Vector2 p,float y) { return Point(p.x,y,p.y); }
        static Vector3[] ToVec3(float[] a) { var v=new Vector3[a.Length/3];for(int i=0;i<v.Length;i++)v[i]=new Vector3(a[i*3],a[i*3+1],-a[i*3+2]);return v; }
        static Color FromHex(string hex) { Color c;return ColorUtility.TryParseHtmlString("#"+hex,out c)?c:Color.white; }
        static Color FromInt(int c) { return new Color(((c>>16)&255)/255f,((c>>8)&255)/255f,(c&255)/255f,1); }
        Mesh ReadMesh(BinaryReader r,int id) {
            var p=ReadFloats(r);var n=ReadFloats(r);var uv=ReadFloats(r);var colors=ReadFloats(r);
            int length=r.ReadInt32();int[] indices=new int[length==0?p.Length/3:length];
            if(length==0)for(int j=0;j<indices.Length;j++)indices[j]=j;
            else for(int j=0;j<length;j++)indices[j]=r.ReadInt32();
            var mesh=new Mesh{name="Geometry "+id,indexFormat=p.Length/3>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=ToVec3(p);
            if(n.Length==p.Length)mesh.normals=ToVec3(n);
            if(uv.Length/2==p.Length/3) {
                var v=new Vector2[uv.Length/2];for(int j=0;j<v.Length;j++)v[j]=new Vector2(uv[j*2],uv[j*2+1]);mesh.uv=v;
            }
            var c=new Color[p.Length/3];
            for(int j=0;j<c.Length;j++)c[j]=colors.Length==p.Length?new Color(colors[j*3],colors[j*3+1],colors[j*3+2],1).gamma:Color.white;
            mesh.colors=c;mesh.triangles=indices;
            if(n.Length!=p.Length)mesh.RecalculateNormals();
            mesh.RecalculateBounds();return mesh;
        }
        Material ReadMaterial(BinaryReader r,int index) {
            string kind=ReadString(r),hex=ReadString(r),em=ReadString(r);
            float opacity=r.ReadSingle(),shine=r.ReadSingle();bool transparent=r.ReadInt32()!=0,label=r.ReadInt32()!=0;
            Shader sh=Resources.Load<Shader>(transparent&&opacity<.95f?"Parcel/Glass":"Parcel/WorldSurface");
            if(sh==null)sh=Shader.Find("Standard");
            var m=new Material(sh){name=kind+"_"+index,enableInstancing=!(transparent&&opacity<.95f)};
            Color c=FromHex(hex);c.a=opacity;
            m.SetColor("_Color",c);
            if(transparent&&opacity<.95f)return m;
            m.SetColor("_InstanceColor",Color.white);
            m.SetColor("_EmissionColor",em!="000000"?FromHex(em):kind=="light"?new Color(.65f,.5f,.22f):Color.black);
            m.SetFloat("_Metallic",kind=="metal"||shine>80? .48f:hex=="45675b"? .25f:0);
            m.SetFloat("_Glossiness",kind=="metal"||shine>80? .64f:kind=="glass"? .72f:hex=="45675b"? .62f:.13f);
            string texName=label?"sign_"+index:kind;
            var tex=Resources.Load<Texture2D>("Parcel/Textures/"+texName);
            if(tex!=null){
                tex.wrapMode=label?TextureWrapMode.Clamp:TextureWrapMode.Repeat;tex.filterMode=FilterMode.Bilinear;
                m.SetTexture("_MainTex",tex);
                m.SetFloat("_WorldTexture",label?0:kind=="fabric"?3.8f:kind=="wood"||kind=="roof"||kind=="brick"? .67f:.42f);
            }
            return m;
        }
        NodeSpec ReadNode(BinaryReader r) {
            var n=new NodeSpec {name=ReadString(r),matrix=ReadMatrix(r),visible=r.ReadInt32()!=0,geometry=r.ReadInt32(),material=r.ReadInt32()};
            n.children=new NodeSpec[r.ReadInt32()];for(int i=0;i<n.children.Length;i++)n.children[i]=ReadNode(r);
            return n;
        }
        static void SetTransform(Transform t,Matrix4x4 m) {
            Vector3 x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2);
            t.localPosition=m.GetColumn(3);
            var scale=new Vector3(x.magnitude,y.magnitude,z.magnitude);
            if(scale.x<.000001f)scale.x=.000001f;if(scale.y<.000001f)scale.y=.000001f;if(scale.z<.000001f)scale.z=.000001f;
            t.localRotation=Quaternion.LookRotation(z/scale.z,y/scale.y);
            t.localScale=scale;
        }
        GameObject InstantiateNode(NodeSpec n,Transform parent) {
            var go=new GameObject(string.IsNullOrEmpty(n.name)?(n.geometry>=0?"Surface":"Group"):n.name);
            go.transform.SetParent(parent,false);SetTransform(go.transform,n.matrix);
            if(n.geometry>=0){
                go.AddComponent<MeshFilter>().sharedMesh=meshes[n.geometry];
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=materials[n.material];
                renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;
            }
            foreach(var child in n.children)InstantiateNode(child,go.transform);
            go.SetActive(n.visible);return go;
        }
        void LoadBinary() {
            TextAsset asset=Resources.Load<TextAsset>("Parcel/world");
            if(asset==null)throw new IOException("Missing world.bytes");
            byte[] packed=asset.bytes;
            Stream input=new MemoryStream(packed,false);
            // The cloud repository stores the same world data losslessly compressed.
            if(packed.Length>=2 && packed[0]==0x1f && packed[1]==0x8b)
                input=new GZipStream(input,CompressionMode.Decompress);
            using(var r=new BinaryReader(input)){
                if(r.ReadInt32()!=0x50444c31)throw new IOException("Invalid world format");
                meshes=new Mesh[r.ReadInt32()];for(int i=0;i<meshes.Length;i++)meshes[i]=ReadMesh(r,i);
                materials=new Material[r.ReadInt32()];for(int i=0;i<materials.Length;i++)materials[i]=ReadMaterial(r,i);
                int worldCount=r.ReadInt32();for(int i=0;i<worldCount;i++)InstantiateNode(ReadNode(r),Root.transform);
                int batchCount=r.ReadInt32();
                for(int i=0;i<batchCount;i++){
                    var b=new Batch {mesh=r.ReadInt32(),lod=r.ReadInt32(),material=r.ReadInt32(),center=new Vector2(r.ReadSingle(),r.ReadSingle())};
                    int count=r.ReadInt32();b.matrices=new Matrix4x4[count];var colors=new Vector4[count];
                    for(int j=0;j<count;j++){b.matrices[j]=ReadMatrix(r);Color c=FromInt(r.ReadInt32());colors[j]=new Vector4(c.r,c.g,c.b,1);}
                    b.block=new MaterialPropertyBlock();b.block.SetVectorArray("_InstanceColor",colors);batches.Add(b);
                }
                int modelCount=r.ReadInt32();for(int i=0;i<modelCount;i++)models[ReadString(r)]=ReadNode(r);
                if(r.BaseStream.ReadByte()!=-1)throw new IOException("Trailing binary data");
            }
            Debug.Log("Parcel world loaded: "+meshes.Length+" geometries, "+batches.Count+" batches, "+models.Count+" models, "+Checkpoints.Length+" events.");
        }
        public GameObject Model(string key,Transform parent) {
            if(!models.TryGetValue(key,out NodeSpec n))throw new ArgumentException("Model "+key);
            return InstantiateNode(n,parent);
        }
        public static Transform Find(Transform parent,string name) {
            if(parent.name==name)return parent;
            foreach(Transform child in parent){var t=Find(child,name);if(t!=null)return t;}
            return null;
        }
        public void Draw(Vector2 pos,Camera camera) {
            float far=ViewDistance+33;
            foreach(var b in batches){
                float dist=Vector2.Distance(pos,b.center);if(dist>far)continue;
                int id=(b.lod>=0&&dist>80)?b.lod:b.mesh;
                bool shadow=dist<73;
                if(SystemInfo.supportsInstancing&&materials[b.material].enableInstancing)
                    Graphics.DrawMeshInstanced(meshes[id],0,materials[b.material],b.matrices,b.matrices.Length,b.block,shadow?ShadowCastingMode.On:ShadowCastingMode.Off,true,0,camera,LightProbeUsage.Off);
                else if(dist<95){
                    // Compatibility fallback. Intended mobile targets support instancing.
                    foreach(var matrix in b.matrices)Graphics.DrawMesh(meshes[id],matrix,materials[b.material],0,camera);
                }
            }
        }
        static float Smooth(float a,float b,float t){float u=Mathf.Clamp01((t-a)/(b-a));return u*u*(3-2*u);}
        public static float Terrain(float x,float z) {
            float a=.12f*Mathf.Sin(x*.07f)*Mathf.Cos(z*.056f)+.09f*Mathf.Sin(z*.09f+x*.035f);
            float h=Smooth(67,124,Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)))*(1-.75f*Smooth(83,111,x));
            return (a+h*(.8f+.65f*Mathf.Sin(x*.046f+z*.035f)+.32f*Mathf.Cos(z*.075f)))*(x<-95?1-Smooth(95,137,-x):1);
        }
        void BuildGrid() {
            for(int k=0;k<Map.obstacles.Length;k++){
                var o=Map.obstacles[k];float w=o.circle?o.r:o.w/2,d=o.circle?o.r:o.d/2;
                for(int i=Mathf.FloorToInt((o.x-w-2.2f)/10);i<=Mathf.FloorToInt((o.x+w+2.2f)/10);i++)
                    for(int j=Mathf.FloorToInt((o.z-d-2.2f)/10);j<=Mathf.FloorToInt((o.z+d+2.2f)/10);j++){
                        var key=new Vector2Int(i,j);
                        if(!grid.TryGetValue(key,out var list)){list=new List<int>();grid[key]=list;}list.Add(k);
                    }
            }
        }
        public bool Collider(Vector2 p,float radius=.25f) {
            float lo=p.x<-1095?-247:p.x<-100?-99:p.x<465?-95:-137;
            float hi=p.x<-1095?257:p.x<-100?129:p.x<465?94:140;
            if(p.x<-1658+radius||p.x>875-radius||p.y<lo+radius||p.y>hi-radius)return true;
            if(grid.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x/10),Mathf.FloorToInt(p.y/10)),out var list))
                foreach(int i in list){
                    var o=Map.obstacles[i];if(o.disabled)continue;
                    if(o.circle){if((p-new Vector2(o.x,o.z)).sqrMagnitude<(o.r+radius)*(o.r+radius))return true;}
                    else if(Mathf.Abs(p.x-o.x)<o.w/2+radius&&Mathf.Abs(p.y-o.z)<o.d/2+radius)return true;
                }
            return false;
        }
        static bool InRoom(Vector2 p,RoomData h){return Mathf.Abs(p.x-h.x)<h.w/2-.14f&&Mathf.Abs(p.y-h.z)<h.d/2-.14f;}
        RoomData Room(string r){switch(r){case "villa":return Map.villa;case "home":return Map.home;case "gang":return Map.gangBase;default:return Map.garageHome;}}
        public string RoomAt(Vector2 p){if(InRoom(p,Map.villa))return "villa";if(InRoom(p,Map.home))return "home";if(InRoom(p,Map.gangBase))return "gang";if(InRoom(p,Map.garageHome))return "garage";return "";}
        int RampAt(Vector2 p,int floor,string room){
            RoomData h=Room(room);float x=p.x-h.x,z=p.y-h.z;
            if(room=="villa"){for(int i=0;i<Map.villaRamps.Length;i++){var r=Map.villaRamps[i];if(floor>=r.low&&floor<=r.high&&x>r.x0&&x<r.x1&&z>r.z0&&z<r.z1)return i;}}
            else if(room=="home"&&x>-4.38f&&x<-2.42f&&z>-3.05f&&z<2.8f)return 0;
            else if(room=="gang"&&x>2.95f&&x<5.12f&&z>-2.80f&&z<2.82f)return 0;
            return -1;
        }
        RampData RampDef(string room,int id){
            if(room=="villa")return Map.villaRamps[id];
            return new RampData{low=0,high=1,up=-1,z0=room=="home"?-3.05f:-2.8f,z1=room=="home"?2.8f:2.82f};
        }
        static bool Blocks(Vector2 p,Obstacle[] blocks,float r=.24f){
            if(blocks==null)return false;
            foreach(var b in blocks)if(Mathf.Abs(p.x-b.x)<b.w/2+r&&Mathf.Abs(p.y-b.z)<b.d/2+r)return true;
            return false;
        }
        bool InsideCollision(Vector2 p,Vector2 from){
            string dest=RoomAt(p);
            if(Interior!=""&&dest!=Interior&&Floor>0)return true;
            if(dest==""||dest=="garage")return false;
            var h=Room(dest);Vector2 local=p-new Vector2(h.x,h.z);
            int level=dest==Interior?Floor:0,next=RampAt(p,level,dest),old=dest==Interior?RampAt(from,level,dest):-1;
            if(next>=0&&next!=old){
                var rr=RampDef(dest,next);float entry=(level==rr.low&&rr.up==1)||(level==rr.high&&rr.up==-1)?rr.z0:rr.z1;
                if(Mathf.Abs(from.y-h.z-entry)>.52f)return true;
            }
            if(dest=="villa")return Blocks(local,Map.villaBlocks[old>=0?RampDef(dest,old).low:level].blocks);
            if(dest=="gang")return Blocks(local,Map.gangFloorBlocks[old>=0?0:level].blocks);
            if(local.x>-2.41f&&local.x<-2.1f&&local.y>-3.03f&&local.y<2.77f)return true;
            if(level==1&&old<0){
                if(Blocks(local,Map.upperBlocks))return true;
                for(int i=0;i<Map.bedroomDoors.Length;i++){var b=Map.bedroomDoors[i];if(!bedroomOpen[i]&&Mathf.Abs(p.x-b.x)<.31f&&Mathf.Abs(p.y-b.z)<.85f)return true;}
            }
            if(level==0) {
                if(Mathf.Abs(local.x-1.65f)<.96f&&Mathf.Abs(local.y+1.05f)<.68f)return true;
                if(Mathf.Abs(local.x-2.25f)<2.14f&&Mathf.Abs(local.y+3.18f)<.60f)return true;
                if(Mathf.Abs(local.x+1.4f)<.815f&&Mathf.Abs(local.y+1.52f)<1.14f)return true;
                if(Mathf.Abs(local.x-3.75f)<.75f&&Mathf.Abs(local.y-2.92f)<.50f)return true;
            }
            return false;
        }
        public void UpdateRoom(Vector2 p) {
            var r=RoomAt(p);if(r!=Interior){Interior=r;Floor=0;Ramp=-1;}
            if(r==""||r=="garage")return;
            int next=RampAt(p,Floor,r);
            if(Ramp>=0&&next<0){
                var rr=RampDef(r,Ramp);float z=p.y-Room(r).z;
                if(z<=rr.z0)Floor=rr.up==1?rr.low:rr.high;
                else if(z>=rr.z1)Floor=rr.up==1?rr.high:rr.low;
            }
            Ramp=next;
        }
        public float FloorY(Vector2 p) {
            var r=RoomAt(p);if(r=="")return Terrain(p.x,p.y);
            var h=Room(r);if(r=="garage")return h.y+.055f;
            float rise=r=="home"?2.67f:r=="villa"?Map.villaRise:Map.gangRise;int f=Interior==r?Floor:0;
            int ramp=RampAt(p,f,r);if(ramp>=0){var rr=RampDef(r,ramp);float t=Mathf.Clamp01((p.y-h.z-rr.z0)/(rr.z1-rr.z0));if(rr.up==-1)t=1-t;return h.y+.085f+rise*(rr.low+t);}
            return h.y+.085f+rise*f;
        }
        public bool Valid(Vector2 p,Vector2 from,string vehicle,float h){
            if(vehicle=="walk")return !Collider(p,.25f)&&!InsideCollision(p,from);
            if(RoomAt(p)!="")return false;
            if(vehicle=="car"){
                if(Collider(p,.76f))return false;
                Vector2 f=new Vector2(Mathf.Sin(h),-Mathf.Cos(h)),right=new Vector2(Mathf.Cos(h),Mathf.Sin(h));
                for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b+=2)if(Collider(p+f*(a*1.65f)+right*(b*.67f),.23f))return false;
                return true;
            }
            return !Collider(p,.39f);
        }
        public void SetDoor(int i,bool open,bool instant){
            DoorOpen[i]=open;int id=Map.doorIndices[i];if(id>=0)Map.obstacles[id].disabled=open;
            if(instant&&doors[i]!=null)doors[i].localRotation=DoorRotation(i,open);
        }
        static Quaternion DoorRotation(int i,bool open) {
            float a=open?(i==1?-91.8f:i==3?97.2f:-100.8f):0;
            return i==1?Quaternion.Euler(a,0,0):Quaternion.Euler(0,a,0);
        }
        public int NearDoor(Vector2 p){float best=2.25f;int found=-1;for(int i=0;i<4;i++){var o=Map.obstacles[Map.doorIndices[i]];float d=Vector2.Distance(p,new Vector2(o.x,o.z));if(d<best){best=d;found=i;}}return found;}
        public bool HasDoor(Vector2 p) {
            if(Floor==0&&NearDoor(p)>=0)return true;
            if(Interior=="home"&&Floor==1)foreach(var d in Map.bedroomDoors)if(Vector2.Distance(p,new Vector2(d.x,d.z))<1.6f)return true;
            return false;
        }
        public void ToggleDoor(Vector2 p){
            if(Interior=="home"&&Floor==1){for(int i=0;i<Map.bedroomDoors.Length;i++){var d=Map.bedroomDoors[i];if(Vector2.Distance(p,new Vector2(d.x,d.z))<1.6f){bedroomOpen[i]=!bedroomOpen[i];return;}}}
            int j=NearDoor(p);if(j<0)return;var o=Map.obstacles[Map.doorIndices[j]];
            if(DoorOpen[j]&&Mathf.Abs(p.x-o.x)<o.w/2+.38f&&Mathf.Abs(p.y-o.z)<.5f)return;
            SetDoor(j,!DoorOpen[j],false);
        }
        public void TickDoors(float dt){
            for(int i=0;i<doors.Length;i++)if(doors[i]!=null)doors[i].localRotation=Quaternion.Slerp(doors[i].localRotation,DoorRotation(i,DoorOpen[i]),Mathf.Clamp01(dt*4));
            for(int i=0;i<bedrooms.Length;i++)if(bedrooms[i]!=null)bedrooms[i].localRotation=Quaternion.Slerp(bedrooms[i].localRotation,Quaternion.Euler(0,bedroomOpen[i]?86:0,0),Mathf.Clamp01(dt*5));
        }
        public int NearestGraph(Vector2 p){int found=0;float best=float.PositiveInfinity;for(int i=0;i<Graph.Length;i++){float d=(new Vector2(Graph[i].x,Graph[i].z)-p).sqrMagnitude;if(d<best){best=d;found=i;}}return found;}
        public Vector2 GraphPos(int id){return new Vector2(Graph[id].x,Graph[id].z);}
        struct HeapItem { public int id; public float score; public HeapItem(int i,float s){id=i;score=s;} }
        sealed class MinHeap{
            readonly List<HeapItem> a=new List<HeapItem>();
            public int Count=>a.Count;
            public void Push(HeapItem h){a.Add(h);int i=a.Count-1;while(i>0){int j=(i-1)/2;if(a[j].score<=h.score)break;a[i]=a[j];i=j;}a[i]=h;}
            public HeapItem Pop(){var v=a[0];var end=a[a.Count-1];a.RemoveAt(a.Count-1);if(a.Count==0)return v;int i=0;while(i*2+1<a.Count){int j=i*2+1;if(j+1<a.Count&&a[j+1].score<a[j].score)j++;if(a[j].score>=end.score)break;a[i]=a[j];i=j;}a[i]=end;return v;}
        }
        public List<Vector2> Path(Vector2 from,Vector2 to){
            int s=NearestGraph(from),end=NearestGraph(to),n=Graph.Length;float[] dist=new float[n];int[] prev=new int[n];bool[] closed=new bool[n];
            for(int i=0;i<n;i++){dist[i]=float.PositiveInfinity;prev[i]=-1;}
            var heap=new MinHeap();dist[s]=0;heap.Push(new HeapItem(s,0));Vector2 ep=GraphPos(end);
            while(heap.Count>0){
                int i=heap.Pop().id;if(closed[i])continue;if(i==end)break;closed[i]=true;Vector2 p=GraphPos(i);
                foreach(int j in Graph[i].edges){float d=dist[i]+Vector2.Distance(p,GraphPos(j));if(d<dist[j]){dist[j]=d;prev[j]=i;heap.Push(new HeapItem(j,d+Vector2.Distance(GraphPos(j),ep)));}}
            }
            var path=new List<Vector2>();
            if(float.IsPositiveInfinity(dist[end])){path.Add(from);path.Add(to);return path;}
            for(int i=end;i>=0;i=prev[i]){path.Add(GraphPos(i));if(i==s)break;}path.Reverse();return path;
        }
        public void ResetRoute(){lastRoute=new Vector2(float.PositiveInfinity,float.PositiveInfinity);routeVisible=false;routeObject.SetActive(false);}
        public void Route(Vector2 p,Vector2 target,bool visible) {
            if(!visible||Vector2.Distance(p,target)<8){routeObject.SetActive(false);routeVisible=false;return;}
            if(routeVisible&&Vector2.Distance(lastRoute,p)<18&&Vector2.Distance(routeTarget,target)<.1f)return;
            lastRoute=p;routeTarget=target;routeVisible=true;
            var path=Path(p,target);var v=new List<Vector3>();var indices=new List<int>();var colors=new List<Color>();var uv=new List<Vector2>();
            Action<Vector2> add=(q)=>{indices.Add(v.Count);v.Add(Point(q,Terrain(q.x,q.y)+.11f));colors.Add(Color.white);uv.Add(Vector2.zero);};
            for(int i=0;i<path.Count-1;i+=3){
                Vector2 a=path[i],b=path[Mathf.Min(i+3,path.Count-1)],d=b-a;if(d.magnitude<.02f)continue;
                Vector2 side=new Vector2(-d.y,d.x).normalized*.15f,tip=a+d*.68f;
                add(a-side);add(a+side);add(tip+side);add(a-side);add(tip+side);add(tip-side);
                if(i%12==0){Vector2 u=d.normalized;add(tip+u*.48f);add(tip-u*.23f+side*3);add(tip-u*.23f-side*3);}
            }
            routeMesh.Clear();routeMesh.SetVertices(v);routeMesh.SetColors(colors);routeMesh.SetUVs(0,uv);routeMesh.SetTriangles(indices,0);routeMesh.RecalculateNormals();routeMesh.RecalculateBounds();routeObject.SetActive(v.Count>0);
        }
        public void Dispose(){
            if(Root!=null)UnityEngine.Object.Destroy(Root);
            if(meshes!=null)foreach(var m in meshes)UnityEngine.Object.Destroy(m);
            if(materials!=null)foreach(var m in materials)UnityEngine.Object.Destroy(m);
            if(routeMesh!=null)UnityEngine.Object.Destroy(routeMesh);if(routeMaterial!=null)UnityEngine.Object.Destroy(routeMaterial);
        }
    }
}
