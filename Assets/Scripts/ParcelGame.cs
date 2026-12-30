using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ParcelDelivery
{
    public sealed class ParcelGame : MonoBehaviour
    {
        ParcelWorld world;
        Camera cam;
        Light sun;
        Transform modelsRoot;
        readonly Dictionary<string,GameObject> vehicles=new Dictionary<string,GameObject>();
        readonly Dictionary<string,GameObject> actors=new Dictionary<string,GameObject>();
        readonly Dictionary<string,GameObject> cargo=new Dictionary<string,GameObject>();
        GameObject rider,riderBike,riderMoto,riderCar;
        AudioSource voice,ambient,engine;
        Font font;
        Texture2D dark,green,gold,soft,gradient,joystick;
        GUIStyle button,smallButton,headline,title,text,small,center;
        bool stylesReady;
        bool menu=true,settingsOpen,showTimeline,showStory,playing,speaking;
        bool mounted=true,third=true;
        int current,cash,speedMode;
        Vector2 pos=new Vector2(-46,42),vehiclePos=new Vector2(-46,42),joy,joyCenter;
        float heading=Mathf.PI/2,vehicleHeading=Mathf.PI/2,lookYaw,pitch=-.10f,speed,wheelSpin,pedal,walkMotion;
        string vehicle="bicycle",activeCargo="",voiceId="",engineType="";
        int moveFinger=-1,lookFinger=-1;
        bool sound=true;
        float sense=100,quality=100,fov=100;
        float dialogTimer,toastTimer,lightValue=1;
        string subtitle="",toast="",loadError="";
        Action afterVoice;
        Vector2 scroll;
        bool basketOutbound=false;
        Vector2 priorMouse;
        string lastRoom="";
        float[] modes={60,90,110,150};
        readonly Dictionary<int,string> voiceMap=new Dictionary<int,string>{
            {0,"grandpaIntro"},{2,"radioPay"},{3,"momJuice"},{5,"juicePay"},{6,"momLunch"},{7,"gangOffer"},{10,"gangReward"},{11,"gangJoin"},{13,"grandpaBaskets"},{14,"basketLoad"},{17,"basketPay"},{18,"motoOffer"},{19,"motoBought"},{21,"womanOrder"},{23,"grandmaReward"},{26,"shift1"},{29,"shift2"},{33,"shift3"},{35,"shift4"},{37,"carOffer"},{38,"carBought"},{40,"nightLeader"},{43,"d3Mom"},{44,"d3Leader"},{46,"d3Reward"},{49,"d3Breakfast"},{50,"d3Order0"},{53,"d3Order1"},{55,"d3Order2"},{57,"d3Order3"},{59,"d3Order4"},{61,"d3Order5"},{63,"d3Order6"},{67,"d4Mom"},{69,"d4Order0"},{72,"d4Order1"},{76,"d4Bonus"},{77,"d4Order2"},{80,"d4Order3"},{83,"d4Order4"},{86,"d4Order5"},{89,"d4Order6"},{98,"d5MomMove"},{99,"d5MomLunch"},{100,"d5Order0"},{103,"d5Order1"},{106,"d5Order2"},{109,"d5LeaderCall"},{110,"d5LeaderJob"},{113,"d5LeaderEnd"}
        };
        readonly Dictionary<int,string> sellerLines=new Dictionary<int,string>{
            {95,"Привет, Артём! Есть большой трёхэтажный дом в твоей деревне, с бассейном и хорошим участком. Цена — один миллион рублей."},
            {96,"Отлично, оформляем покупку. Твой старый дом тоже могу продать за пятьсот тысяч."},
            {97,"Старый дом продан. Вот пятьсот тысяч рублей. Поздравляю с переездом!"}
        };
        Checkpoint Cp=>world.Checkpoints[current];
        string VehicleKey=>vehicle=="car"?"Car":vehicle=="motorcycle"?"Moto":"Bike";
        bool Paused=>menu||settingsOpen||showTimeline||showStory;
        float SX=>Screen.width/1280f;float SY=>Screen.height/720f;
        Rect JoyRect=>new Rect(32,530,155,155);
        Rect SettingsRect=>new Rect(1208,18,53,53);
        Rect ViewRect=>new Rect(1006,479,245,47);
        Rect DoorRect=>new Rect(1006,533,245,47);
        Rect MountRect=>new Rect(1006,587,245,47);
        Rect ActionRect=>new Rect(971,643,280,56);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureRuntime() {
            if(FindFirstObjectByType<ParcelGame>()==null)new GameObject("Parcel Game").AddComponent<ParcelGame>();
        }

        void Start(){
            Application.targetFrameRate=60;
            if(Application.isMobilePlatform)Screen.orientation=ScreenOrientation.LandscapeLeft;
            Input.simulateMouseWithTouches=true;
            LoadSettings();
            SetupLighting();
            font=Resources.Load<Font>("Parcel/InterfaceFont");
            try{
                world=new ParcelWorld();
                modelsRoot=new GameObject("Vehicles, characters, cargo").transform;
                foreach(string n in new[]{"Bike","Moto","Car"})vehicles[n]=world.Model(n,modelsRoot);
                foreach(string n in new[]{"Grandpa","Friend","Mom","Seller","Woman","Grandma","EstateAgent","Gang0","Gang1","Gang2","Gang3","Gang4"})actors[n]=world.Model(n,modelsRoot);
                rider=world.Model("Rider",modelsRoot);riderBike=world.Model("RiderBike",modelsRoot);
                riderMoto=world.Model("RiderMoto",modelsRoot);riderCar=world.Model("RiderCar",modelsRoot);
                foreach(string n in new[]{"Radio","Juice","Gift","Parcel","Chest","Basket"})cargo[n]=world.Model(n,modelsRoot);
                voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;
                ambient=gameObject.AddComponent<AudioSource>();ambient.loop=true;ambient.clip=Resources.Load<AudioClip>("Parcel/Audio/forest");if(ambient.clip!=null)ambient.Play();
                engine=gameObject.AddComponent<AudioSource>();engine.loop=true;engine.playOnAwake=false;
                ApplySettings();
                Jump(Mathf.Clamp(PlayerPrefs.GetInt("parcel.checkpoint",0),0,world.Checkpoints.Length-1),false);
            }catch(Exception e){loadError="Ошибка загрузки проекта: "+e.Message;Debug.LogException(e);}
        }
        void SetupLighting(){
            var c=new GameObject("Player Camera");cam=c.AddComponent<Camera>();cam.tag="MainCamera";cam.nearClipPlane=.065f;cam.farClipPlane=280;cam.fieldOfView=90;cam.backgroundColor=new Color(.65f,.78f,.84f);cam.clearFlags=CameraClearFlags.Skybox;c.AddComponent<AudioListener>();
            var sky=Resources.Load<Shader>("Parcel/Sky");if(sky!=null)RenderSettings.skybox=new Material(sky);else cam.clearFlags=CameraClearFlags.SolidColor;
            sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(41,-35,0);sun.color=new Color(1,.88f,.72f);sun.intensity=1.28f;sun.shadows=LightShadows.Soft;RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.61f,.69f,.70f);RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.0036f;RenderSettings.fogColor=new Color(.70f,.77f,.72f);
            QualitySettings.shadowDistance=75;QualitySettings.antiAliasing=2;
        }
        void LoadSettings(){sense=PlayerPrefs.GetFloat("parcel.sense",100);quality=PlayerPrefs.GetFloat("parcel.quality",100);fov=PlayerPrefs.GetFloat("parcel.fov",100);sound=PlayerPrefs.GetInt("parcel.sound",1)!=0;}
        void Save(){PlayerPrefs.SetInt("parcel.checkpoint",current);PlayerPrefs.SetFloat("parcel.sense",sense);PlayerPrefs.SetFloat("parcel.quality",quality);PlayerPrefs.SetFloat("parcel.fov",fov);PlayerPrefs.SetInt("parcel.sound",sound?1:0);PlayerPrefs.Save();}
        void ApplySettings(){
            cam.fieldOfView=Mathf.Lerp(58,100,fov/100);
            sun.shadows=quality>=40?LightShadows.Soft:LightShadows.None;
            QualitySettings.shadowDistance=Mathf.Lerp(28,85,quality/100);
            if(world!=null)world.ViewDistance=Mathf.Lerp(110,220,quality/100);
            if(voice!=null)voice.mute=!sound;if(ambient!=null)ambient.mute=!sound;if(engine!=null)engine.mute=!sound;
        }
        void Begin(){menu=false;playing=true;settingsOpen=showTimeline=showStory=false;joy=Vector2.zero;moveFinger=lookFinger=-1;Save();}
        void MainMenu(){Save();menu=true;playing=false;settingsOpen=showStory=showTimeline=false;speed=0;ClearTouch();}
        void ClearTouch(){joy=Vector2.zero;moveFinger=lookFinger=-1;}
        void Settings(){settingsOpen=!settingsOpen;showTimeline=false;showStory=false;ClearTouch();}
        string Format(int n)=>n.ToString("N0",System.Globalization.CultureInfo.InvariantCulture).Replace(","," ")+" ₽";
        Vector2 Forward=>new Vector2(Mathf.Sin(heading),-Mathf.Cos(heading));
        Vector2 Right=>new Vector2(Mathf.Cos(heading),Mathf.Sin(heading));
        Vector2 Target=>basketOutbound?new Vector2(44.2f,-34.4f):Cp.Target;
        bool HasTarget=>basketOutbound||Cp.targetExists;
        string Goal=>basketOutbound?"Отвези корзинку дедушке":string.IsNullOrEmpty(Cp.goal)?Cp.title:Cp.goal;

        void Jump(int i,bool keep){
            if(voice!=null)voice.Stop();speaking=false;afterVoice=null;voiceId="";subtitle="";dialogTimer=0;
            string previous=vehicle;current=Mathf.Clamp(i,0,world.Checkpoints.Length-1);var cp=Cp;
            cash=cp.cash;vehicle=cp.vehicle;basketOutbound=false;
            if(!keep||previous!=vehicle){
                pos=cp.Position;heading=cp.h;vehiclePos=pos;vehicleHeading=heading;mounted=cp.mounted;third=mounted;
                if(!mounted)vehiclePos=world.GraphPos(world.NearestGraph(pos));
                world.Interior=world.RoomAt(pos);world.Floor=world.Interior=="villa"?cp.villaFloor:world.Interior=="gang"?cp.gangFloor:cp.homeFloor;world.Ramp=-1;
                lookYaw=0;pitch=-.10f;
            }
            foreach(var pair in actors)pair.Value.SetActive(false);
            foreach(var a in cp.actors)if(actors.TryGetValue(a.name,out var n)){
                n.SetActive(true);n.transform.position=ParcelWorld.Point(a.x,a.y,a.z);
                n.transform.rotation=Quaternion.Euler(0,-a.yaw*Mathf.Rad2Deg,0);
            }
            foreach(var pair in vehicles)pair.Value.SetActive(pair.Key==VehicleKey);
            for(int j=0;j<4;j++)world.SetDoor(j,cp.doors[j]||(keep&&world.DoorOpen[j]),true);
            activeCargo="";
            if(current==2)activeCargo="Radio";else if(current==5)activeCargo="Juice";
            else if(current==22||current==23)activeCargo="Gift";else if(current==10)activeCargo="Chest";
            else if(cp.mission.ToLowerInvariant().Contains("drop")||cp.mission=="shiftParcel"||cp.mission=="d5Move")activeCargo="Parcel";
            speed=0;ClearTouch();world.ResetRoute();RenderModels(0);UpdateCamera(true);Save();
        }
        void ToggleMount(){
            if(speaking)return;
            if(mounted){
                mounted=false;speed=0;vehiclePos=pos;vehicleHeading=heading;
                foreach(float d in new[]{1.35f,-1.35f,2.1f,-2.1f}){Vector2 p=pos+Right*d;if(world.Valid(p,pos,"walk",heading)){pos=p;break;}}
                third=false;
            }else if(world.RoomAt(pos)==""&&Vector2.Distance(pos,vehiclePos)<4){pos=vehiclePos;heading=vehicleHeading;mounted=true;third=true;lookYaw=0;}
            world.UpdateRoom(pos);
        }
        bool CanComplete(){
            if(speaking||current>=world.Checkpoints.Length-1)return false;
            if(!HasTarget)return true;
            float radius=mounted?8.5f:3.2f;
            string m=Cp.mission;
            if(Array.IndexOf(new[]{"d5Buy","d5Sell","d5Lunch","d5Move","d5Raid","d5Return","d5Share","d5Seller","gangWeapon","visitBase","sleep","nightBed","d3Bed","d4Bed","lunch","raidBreakfast","d4Breakfast"},m)>=0){if(mounted)return false;radius=3;}
            if((m=="sleep"||m=="nightBed"||m=="d3Bed"||m=="d4Bed")&&world.Floor!=1)return false;
            if(m=="d5Lunch"&&(world.Interior!="villa"||world.Floor!=0))return false;
            return Vector2.Distance(pos,Target)<=radius;
        }
        string ActionText(){
            if(basketOutbound)return "Передать корзинку";
            if(Cp.mission=="d4Clash"||Cp.mission=="d5Raid")return "Продолжить сцену";
            if(!string.IsNullOrEmpty(Cp.action))return Cp.action;
            if(!HasTarget)return "Продолжить";
            if(Cp.mission.ToLowerInvariant().Contains("drop")||Array.IndexOf(new[]{"milk","juice","radio","forestDelivery","shiftParcel"},Cp.mission)>=0)return "Доставить";
            return "Взаимодействовать";
        }
        void Complete(){
            if(!CanComplete())return;
            int i=current;
            Action finish=()=>Advance(i);
            if(voiceMap.TryGetValue(i,out string id)&&world.Voices.ContainsKey(id)&&!basketOutbound){Speak(id,finish);return;}
            if(sellerLines.TryGetValue(i,out string line)){TextScene("Продавец домов\n"+line,5.5f,finish);return;}
            if(i==45||i==46||i==74||i==75||i==111){TextScene("Сюжетная сцена · проходит некоторое время…",2.4f,finish);return;}
            finish();
        }
        void Advance(int i){
            if(i!=current)return;
            if(i>=14&&i<=16&&!basketOutbound){basketOutbound=true;activeCargo="Basket";world.ResetRoute();return;}
            int oldCash=cash;bool reset=i==19||i==25||i==38||i==42||i==66||i==93;
            Jump(i+1,!reset);
            if(oldCash!=cash){toast=(cash>oldCash?"+":"−")+Format(Mathf.Abs(cash-oldCash));toastTimer=3;}
        }
        void Speak(string id,Action callback){
            voiceId=id;afterVoice=callback;speaking=true;speed=0;
            voice.clip=Resources.Load<AudioClip>("Parcel/Voices/"+id);
            if(voice.clip!=null){voice.mute=!sound;voice.Play();dialogTimer=Mathf.Max(.4f,voice.clip.length);}
            else {dialogTimer=world.Voices[id].duration;subtitle="";}
        }
        void TextScene(string s,float duration,Action callback){speaking=true;subtitle=s;dialogTimer=duration;afterVoice=callback;voiceId="";speed=0;}
        void TickDialog(float dt){
            dialogTimer-=dt;
            if(voiceId!=""&&world.Voices.TryGetValue(voiceId,out var data)){
                float t=voice.clip!=null?voice.time:data.duration-dialogTimer;subtitle="";
                foreach(var c in data.cues)if(t>=c.start&&t<=c.end){subtitle=c.text;break;}
                string actor=data.role==1?"Grandpa":data.role==2?"Friend":data.role==3?"Mom":data.role==4?"Gang1":data.role==5?"Seller":data.role==6?"Woman":"Grandma";
                if(actors.TryGetValue(actor,out var obj)&&data.envelope!=null&&data.envelope.Length>0){
                    var mouth=ParcelWorld.Find(obj.transform,"Mouth");
                    if(mouth!=null){float k=data.envelope[Mathf.Clamp((int)(t*25),0,data.envelope.Length-1)];var s=mouth.localScale;s.y=.009f+.026f*k;mouth.localScale=s;}
                }
            }
            if(dialogTimer<=0){speaking=false;subtitle="";voiceId="";voice.Stop();foreach(var obj in actors.Values){var m=ParcelWorld.Find(obj.transform,"Mouth");if(m!=null){var s=m.localScale;s.y=.009f;m.localScale=s;}}var next=afterVoice;afterVoice=null;next?.Invoke();}
        }
        void MoveStep(Vector2 delta){
            int n=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.17f));Vector2 d=delta/n;string kind=mounted?vehicle:"walk";
            for(int i=0;i<n;i++){
                Vector2 x=pos+new Vector2(d.x,0);if(world.Valid(x,pos,kind,heading))pos=x;else if(mounted)speed*=.73f;
                Vector2 z=pos+new Vector2(0,d.y);if(world.Valid(z,pos,kind,heading))pos=z;else if(mounted)speed*=.73f;
                world.UpdateRoom(pos);
            }
            if(mounted)vehiclePos=pos;
        }
        void Update(){
            if(world==null||cam==null)return;
            float dt=Mathf.Min(Time.deltaTime,.05f);
            if(Input.GetKeyDown(KeyCode.Escape)){if(showTimeline){showTimeline=false;settingsOpen=true;}else Settings();}
            world.TickDoors(dt);
            if(Paused){
                if(voice.isPlaying)voice.Pause();
                if(menu){var p=new Vector2(-37,42);cam.transform.position=ParcelWorld.Point(p.x+Mathf.Sin(Time.time*.12f),4.5f,p.y+5);cam.transform.LookAt(ParcelWorld.Point(-16,1.6f,36));}
                return;
            }
            if(!playing)return;
            if(speaking){if(voice.clip!=null&&!voice.isPlaying&&dialogTimer>0&&voiceId!="")voice.UnPause();TickDialog(dt);UpdateCamera(false);return;}
            ReadInput(dt);
            if(toastTimer>0)toastTimer-=dt;
            var input=joy;
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))input.y-=1;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))input.y+=1;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))input.x-=1;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))input.x+=1;
            input=Vector2.ClampMagnitude(input,1);walkMotion=Mathf.Lerp(walkMotion,input.magnitude,dt*10);
            if(mounted){
                float vmax=(vehicle=="car"?modes[speedMode]:vehicle=="motorcycle"?50:22)/3.6f;
                float want=input.y<=0?-input.y*vmax:-input.y*vmax*.52f;
                float accel=Mathf.Abs(input.y)<.05f||Mathf.Sign(want)!=Mathf.Sign(speed)?15:vehicle=="car"?8.5f:4.8f;
                speed=Mathf.MoveTowards(speed,want,accel*dt);
                if(Mathf.Abs(input.x)>.04f){
                    float next=heading+input.x*(vehicle=="car"?1.8f:2.45f)*(.65f+.35f*Mathf.Min(1,Mathf.Abs(speed)/4))*dt*(speed<-.2f?-1:1);
                    if(world.Valid(pos,pos,vehicle,next))heading=next;
                }
                MoveStep(Forward*speed*dt);
            }else{speed=0;MoveStep((Forward*-input.y+Right*input.x)*3.1f*dt);}
            if(lastRoom!=world.Interior){if(world.Interior!="")third=false;lastRoom=world.Interior;}
            world.Route(mounted?pos:vehiclePos,Target,HasTarget);
            RenderModels(dt);UpdateCamera(false);TickAudio();
            float dark=Cp.night? .36f:Cp.phase=="evening"? .72f:1;
            lightValue=Mathf.Lerp(lightValue,dark,dt*.65f);sun.intensity=1.28f*lightValue;
            RenderSettings.ambientLight=new Color(.61f,.69f,.70f)*lightValue;
            if(RenderSettings.skybox!=null)RenderSettings.skybox.SetFloat("_Daylight",lightValue);
        }
        void LateUpdate(){if(world!=null&&cam!=null)world.Draw(menu?new Vector2(-37,42):pos,cam);}
        void TickAudio(){
            ambient.mute=!sound;ambient.volume=.32f;
            string desired=mounted&&vehicle!="bicycle"?vehicle:"";
            if(engineType!=desired){engineType=desired;engine.Stop();if(desired!=""){engine.clip=Resources.Load<AudioClip>("Parcel/Audio/"+(vehicle=="car"?"car":"moto"));if(engine.clip!=null)engine.Play();}}
            engine.mute=!sound;engine.pitch=.75f+Mathf.Min(1.7f,Mathf.Abs(speed)*.048f);engine.volume=Mathf.Lerp(.04f,.30f,Mathf.Clamp01(Mathf.Abs(speed)/16));
        }
        void ReadInput(float dt){
            if(Input.GetKeyDown(KeyCode.E))Complete();
            if(Input.GetKeyDown(KeyCode.F))ToggleMount();
            if(Input.GetKeyDown(KeyCode.R)&&!mounted)world.ToggleDoor(pos);
            if(Input.GetKeyDown(KeyCode.V))third=!third;
            if(Input.GetKeyDown(KeyCode.Alpha1))speedMode=0;if(Input.GetKeyDown(KeyCode.Alpha2))speedMode=1;if(Input.GetKeyDown(KeyCode.Alpha3))speedMode=2;if(Input.GetKeyDown(KeyCode.Alpha4))speedMode=3;
            Vector2 mouse=Input.mousePosition;if(Input.GetMouseButton(1)&&!Input.GetMouseButtonDown(1))Rotate(new Vector2((mouse.x-priorMouse.x)/SX,-(mouse.y-priorMouse.y)/SY));priorMouse=mouse;
            foreach(Touch t in Input.touches){
                Vector2 p=new Vector2(t.position.x/SX,(Screen.height-t.position.y)/SY);
                if(t.phase==TouchPhase.Began){
                    if(JoyRect.Contains(p)&&moveFinger<0){moveFinger=t.fingerId;joyCenter=JoyRect.center;SetJoy(p);}
                    else if(SettingsRect.Contains(p)){Settings();return;}
                    else if(ViewRect.Contains(p)){third=!third;}
                    else if(DoorRect.Contains(p)&&!mounted&&world.HasDoor(pos)){world.ToggleDoor(pos);}
                    else if(MountRect.Contains(p)&&(mounted||world.RoomAt(pos)==""&&Vector2.Distance(pos,vehiclePos)<4)){ToggleMount();}
                    else if(ActionRect.Contains(p)&&CanComplete()){Complete();}
                    else if(mounted&&vehicle=="car"&&p.x>=205&&p.x<=269&&p.y>=488&&p.y<=643){speedMode=Mathf.Clamp((int)((p.y-488)/39),0,3);}
                    else if(p.x>380&&lookFinger<0){lookFinger=t.fingerId;}
                }else if(t.phase==TouchPhase.Moved||t.phase==TouchPhase.Stationary){
                    if(t.fingerId==moveFinger)SetJoy(p);else if(t.fingerId==lookFinger&&t.phase==TouchPhase.Moved)Rotate(new Vector2(t.deltaPosition.x/SX,-t.deltaPosition.y/SY));
                }else if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled){
                    if(t.fingerId==moveFinger){moveFinger=-1;joy=Vector2.zero;}if(t.fingerId==lookFinger)lookFinger=-1;
                }
            }
        }
        void SetJoy(Vector2 p){joy=Vector2.ClampMagnitude((p-joyCenter)/65,1);}
        void Rotate(Vector2 d){
            float s=Mathf.Lerp(.0013f,.005f,sense/100);
            if(mounted)lookYaw=Mathf.Clamp(lookYaw+d.x*s,-Mathf.PI,Mathf.PI);else heading+=d.x*s;
            pitch=Mathf.Clamp(pitch-d.y*s,-1.15f,.85f);
        }
        void RenderModels(float dt) {
            var n=vehicles[VehicleKey];
            if(mounted){vehiclePos=pos;vehicleHeading=heading;}
            n.transform.position=ParcelWorld.Point(vehiclePos,ParcelWorld.Terrain(vehiclePos.x,vehiclePos.y)+.035f);
            n.transform.rotation=Quaternion.Euler(0,vehicleHeading*Mathf.Rad2Deg,0);
            wheelSpin+=speed*dt/.35f;
            foreach(string k in new[]{"WheelFront","WheelRear","Wheel0","Wheel1","Wheel2","Wheel3"}){
                var w=ParcelWorld.Find(n.transform,k);if(w!=null)w.localRotation=Quaternion.Euler(wheelSpin*Mathf.Rad2Deg,0,0);
            }
            var st=ParcelWorld.Find(n.transform,"SteerFront");if(st!=null)st.localRotation=Quaternion.Euler(0,joy.x*23,0);
            for(int i=0;i<2;i++){var w=ParcelWorld.Find(n.transform,"Steer"+i);if(w!=null)w.localRotation=Quaternion.Euler(0,joy.x*19,0);}
            rider.SetActive(!mounted&&third&&!menu);
            rider.transform.position=ParcelWorld.Point(pos,world.FloorY(pos));rider.transform.rotation=Quaternion.Euler(0,heading*Mathf.Rad2Deg,0);
            riderBike.SetActive(mounted&&VehicleKey=="Bike"&&third&&!menu);riderMoto.SetActive(mounted&&VehicleKey=="Moto"&&third&&!menu);riderCar.SetActive(mounted&&VehicleKey=="Car"&&third&&!menu);
            foreach(GameObject r in new[]{riderBike,riderMoto,riderCar}){r.transform.position=n.transform.position;r.transform.rotation=n.transform.rotation;}
            riderCar.transform.position=n.transform.TransformPoint(new Vector3(-.41f,.5f,-.02f));
            var can=ParcelWorld.Find(n.transform,"MilkCan");if(can!=null)can.gameObject.SetActive(current==0);
            foreach(var pair in cargo){
                pair.Value.SetActive(pair.Key==activeCargo);
                if(pair.Value.activeSelf){Vector3 offset=VehicleKey=="Bike"?new Vector3(0,.94f,-.65f):VehicleKey=="Moto"?new Vector3(0,.89f,-.75f):new Vector3(.28f,.92f,-.78f);pair.Value.transform.position=n.transform.TransformPoint(offset);pair.Value.transform.rotation=n.transform.rotation;}
            }
            if(rider.activeSelf)PoseWalk(rider.transform,Time.time*9,walkMotion);
            if(riderBike.activeSelf){pedal+=dt*Mathf.Abs(speed)*.8f;PosePedal(riderBike.transform,pedal);}
        }
        static void Segment(Transform t,string name,Vector3 a,Vector3 b,float w){
            var n=ParcelWorld.Find(t,name);if(n==null)return;a.z=-a.z;b.z=-b.z;
            Vector3 d=b-a;n.localPosition=(a+b)*.5f;n.localRotation=Quaternion.FromToRotation(Vector3.up,d.normalized);n.localScale=new Vector3(w,d.magnitude,w);
        }
        static void LimbEnd(Transform t,string name,Vector3 p){var n=ParcelWorld.Find(t,name);if(n!=null)n.localPosition=new Vector3(p.x,p.y,-p.z);}
        static void PoseWalk(Transform t,float phase,float amount){
            for(int j=0;j<2;j++){float s=j==1?1:-1,k=Mathf.Sin(phase+j*Mathf.PI)*amount;
                Vector3 foot=new Vector3(s*.12f,.055f+Mathf.Max(0,Mathf.Cos(phase+j*Mathf.PI))*amount*.11f,k*.2f),knee=new Vector3(s*.12f,.43f,k*.08f),hip=new Vector3(s*.105f,.78f,0);
                Segment(t,"UpperLeg"+j,hip,knee,.146f);Segment(t,"LowerLeg"+j,knee,foot,.116f);LimbEnd(t,"Shoe"+j,foot+new Vector3(0,.025f,-.051f));
                Vector3 shoulder=new Vector3(s*.225f,1.28f,0),elbow=new Vector3(s*.245f,1.02f,-k*.10f),hand=new Vector3(s*.23f,.78f,-k*.16f);
                Segment(t,"UpperArm"+j,shoulder,elbow,.14f);Segment(t,"LowerArm"+j,elbow,hand,.106f);LimbEnd(t,"Hand"+j,hand);
            }
        }
        static void PosePedal(Transform t,float phase){
            for(int j=0;j<2;j++){float s=j==1?1:-1,a=phase+j*Mathf.PI;Vector3 foot=new Vector3(s*.18f,.46f+.142f*Mathf.Cos(a),.07f+.142f*Mathf.Sin(a)),knee=new Vector3(s*.155f,.76f,-.23f+.055f*Mathf.Sin(a)),hip=new Vector3(s*.13f,1.05f,.17f);
                Segment(t,"UpperLeg"+j,hip,knee,.146f);Segment(t,"LowerLeg"+j,knee,foot,.116f);LimbEnd(t,"Shoe"+j,foot+new Vector3(0,.025f,-.051f));}
        }
        void UpdateCamera(bool instant){
            float y=world.FloorY(pos),yaw=mounted?heading+lookYaw:heading;
            Vector3 baseP=ParcelWorld.Point(pos,y),forward=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw)),want,target;
            if(third&&world.Interior==""){
                want=baseP-forward*(mounted&&vehicle=="car"?5.6f:3.75f)+Vector3.up*2.9f;
                target=baseP+forward*2.8f+Vector3.up*(1.25f+pitch*3.0f);
            }else{
                want=baseP+Vector3.up*(mounted?(vehicle=="car"?1.42f:1.77f):1.6f);
                if(mounted&&vehicle=="car")want+=new Vector3(Mathf.Cos(heading),0,-Mathf.Sin(heading))*(-.42f);
                target=want+forward*Mathf.Cos(pitch)+Vector3.up*Mathf.Sin(pitch);
            }
            cam.transform.position=instant?want:Vector3.Lerp(cam.transform.position,want,Mathf.Clamp01(Time.deltaTime*14));
            cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position,Vector3.up);
        }

        static Texture2D Solid(Color c){var t=new Texture2D(1,1);t.SetPixel(0,0,c);t.Apply();return t;}
        void InitStyles(){
            if(stylesReady)return;stylesReady=true;
            dark=Solid(new Color(.065f,.12f,.085f,.86f));green=Solid(new Color(.19f,.32f,.23f,.96f));gold=Solid(new Color(.48f,.42f,.25f,.96f));soft=Solid(new Color(.10f,.18f,.13f,.64f));
            gradient=new Texture2D(256,2);for(int x=0;x<256;x++){float a=Mathf.Clamp01(1-x/220f);Color c=new Color(.024f,.052f,.033f,a*.98f);gradient.SetPixel(x,0,c);gradient.SetPixel(x,1,c);}gradient.Apply();
            joystick=new Texture2D(128,128);for(int x=0;x<128;x++)for(int y=0;y<128;y++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,63.5f))/64;joystick.SetPixel(x,y,d<.98f?new Color(.14f,.22f,.16f,d>.90f? .74f:.42f):Color.clear);}joystick.Apply();
            button=Style(25,TextAnchor.MiddleCenter,new Color(.96f,.95f,.89f),green);button.hover.background=gold;button.active.background=gold;button.padding=new RectOffset(14,14,7,7);
            smallButton=Style(19,TextAnchor.MiddleCenter,new Color(.97f,.96f,.90f),soft);smallButton.hover.background=green;smallButton.active.background=gold;
            headline=Style(54,TextAnchor.MiddleLeft,Color.white,null);headline.fontStyle=FontStyle.Bold;
            title=Style(29,TextAnchor.MiddleLeft,new Color(.99f,.98f,.90f),null);title.fontStyle=FontStyle.Bold;
            text=Style(22,TextAnchor.MiddleLeft,new Color(.96f,.96f,.91f),null);text.wordWrap=true;
            small=Style(17,TextAnchor.MiddleLeft,new Color(.76f,.85f,.74f),null);
            center=Style(20,TextAnchor.MiddleCenter,Color.white,null);center.wordWrap=true;
        }
        GUIStyle Style(int size,TextAnchor a,Color c,Texture2D bg){
            var s=new GUIStyle(GUI.skin.label){font=font,fontSize=size,alignment=a};s.normal.textColor=c;if(bg!=null)s.normal.background=bg;s.hover.textColor=c;s.active.textColor=c;return s;
        }
        void Panel(Rect r){GUI.DrawTexture(r,dark);}
        bool Button(Rect r,string s,GUIStyle st=null){return GUI.Button(r,s,st??button);}
        void GameButton(Rect r,string s,Action click,GUIStyle st=null){bool b=Button(r,s,st);if(b&&!Application.isMobilePlatform)click();}
        void OnGUI(){
            InitStyles();Matrix4x4 previous=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(SX,SY,1));
            if(!string.IsNullOrEmpty(loadError)){Panel(new Rect(190,230,900,250));GUI.Label(new Rect(215,250,850,205),loadError,text);GUI.matrix=previous;return;}
            if(world==null){GUI.Label(new Rect(300,300,680,80),"Загрузка деревни…",title);GUI.matrix=previous;return;}
            if(menu)DrawMenu();
            else DrawHud();
            if(settingsOpen)DrawSettings();
            if(showTimeline)DrawTimeline();
            if(showStory)DrawStory();
            GUI.matrix=previous;
        }
        void DrawMenu(){
            GUI.DrawTexture(new Rect(0,0,1000,720),gradient);
            GUI.Label(new Rect(60,77,460,35),"ДЕРЕВНЯ  /  ДОСТАВКА",small);
            GUI.Label(new Rect(58,114,570,150),"Развозка\nпосылок",headline);
            GUI.Label(new Rect(60,267,540,45),"Три деревни. Один путь.",text);
            if(Button(new Rect(60,341,345,53),current>0?"Продолжить":"Играть"))Begin();
            if(Button(new Rect(60,405,345,53),"Новая игра")){Jump(0,false);Begin();}
            if(Button(new Rect(60,469,345,53),"Предыстория")){showStory=true;}
            if(Button(new Rect(60,533,345,53),"Настройки"))Settings();
            if(Button(new Rect(60,597,345,53),"Выход")){Save();Application.Quit();}
        }
        void DrawHud(){
            Panel(new Rect(18,18,455,112));GUI.Label(new Rect(34,24,425,24),Cp.chapter,small);GUI.Label(new Rect(34,52,425,46),Goal,text);
            GUI.Label(new Rect(34,99,415,22),HasTarget?Mathf.RoundToInt(Vector2.Distance(pos,Target))+" м":"",small);
            Panel(new Rect(982,18,214,78));GUI.Label(new Rect(997,25,198,41),Format(cash),title);
            string loc=pos.x<-1095?"Сосновка":pos.x>465?"Берёзовка":pos.x<-150||pos.x>267?"Лесная дорога":"Родная деревня";
            if(world.Interior!="")loc=(world.Interior=="villa"?"Новый дом":world.Interior=="gang"?"Дом банды":"Дом")+" · "+(world.Floor+1)+" этаж";
            GUI.Label(new Rect(997,64,200,26),loc,small);
            GameButton(SettingsRect,"⚙",Settings,smallButton);
            GUI.DrawTexture(JoyRect,joystick);var k=JoyRect.center+joy*43;GUI.DrawTexture(new Rect(k.x-33,k.y-33,66,66),joystick);
            if(mounted){
                GUI.Label(new Rect(202,656,244,36),Mathf.RoundToInt(Mathf.Abs(speed)*3.6f)+" км/ч",title);
                if(vehicle=="car")for(int i=0;i<4;i++){int j=i;if(speedMode==i)GUI.DrawTexture(new Rect(203,488+i*39,68,36),gold);GameButton(new Rect(205,488+i*39,64,36),modes[i].ToString("0"),()=>speedMode=j,smallButton);}
            }
            GameButton(ViewRect,third?"Вид от 1-го лица":"Вид от 3-го лица",()=>third=!third,smallButton);
            if(!mounted&&world.HasDoor(pos))GameButton(DoorRect,world.NearDoor(pos)>=0&&world.DoorOpen[world.NearDoor(pos)]?"Закрыть дверь":"Открыть дверь",()=>world.ToggleDoor(pos),smallButton);
            if(!speaking&&(mounted||world.RoomAt(pos)==""&&Vector2.Distance(pos,vehiclePos)<4))GameButton(MountRect,mounted?"Слезть":vehicle=="car"?"Сесть в машину":"Сесть",ToggleMount,smallButton);
            if(CanComplete())GameButton(ActionRect,ActionText(),Complete);
            GUI.Label(new Rect(628,344,24,30),"·",center);
            if(toastTimer>0){Panel(new Rect(500,145,280,47));GUI.Label(new Rect(500,145,280,47),toast,center);}
            if(!string.IsNullOrEmpty(subtitle)&&speaking){Panel(new Rect(255,570,704,112));GUI.Label(new Rect(274,576,666,100),subtitle,center);}
            if(HasTarget&&Vector2.Distance(pos,Target)<170&&world.Interior=="")DrawMarker(Target,Goal,2.75f);
            var h=Cp.villaSoldOld?world.Map.villa:world.Map.home;if(Vector2.Distance(pos,new Vector2(h.x,h.z))<145&&world.Interior=="")DrawMarker(new Vector2(h.x,h.z),Cp.villaSoldOld?"Твой новый дом":"Твой дом",h.roofY+.7f-ParcelWorld.Terrain(h.x,h.z));
        }
        void DrawMarker(Vector2 p,string label,float y){
            Vector3 screen=cam.WorldToScreenPoint(ParcelWorld.Point(p,ParcelWorld.Terrain(p.x,p.y)+y));
            if(screen.z<.1f)return;
            Vector2 a=new Vector2(screen.x/SX,(Screen.height-screen.y)/SY);
            if(a.x<100||a.x>1180||a.y<90||a.y>580)return;
            string s=label.Length>37?label.Substring(0,35)+"…":label;
            Rect r=new Rect(a.x-120,a.y-18,240,38);Panel(r);GUI.Label(r,s,center);
        }
        void Overlay(){GUI.DrawTexture(new Rect(0,0,1280,720),soft);Panel(new Rect(305,54,670,612));}
        void DrawSettings(){
            Overlay();GUI.Label(new Rect(337,79,590,48),"Настройки",title);
            float old1=sense,old2=quality,old3=fov;bool olds=sound;
            sense=Slider(151,"Чувствительность",sense);quality=Slider(225,"Качество графики",quality);fov=Slider(299,"Угол обзора",fov);
            if(Button(new Rect(337,380,605,45),"Звук: "+(sound?"Включён":"Выключен"),smallButton))sound=!sound;
            if(old1!=sense||old2!=quality||old3!=fov||olds!=sound){ApplySettings();Save();}
            if(Button(new Rect(337,441,605,48),"Лента времени")){showTimeline=true;settingsOpen=false;}
            if(Button(new Rect(337,500,605,48),"Главное меню"))MainMenu();
            if(Button(new Rect(337,559,605,48),"Назад")){settingsOpen=false;ClearTouch();}
        }
        float Slider(float y,string s,float v){GUI.Label(new Rect(337,y,500,28),s+"  "+Mathf.RoundToInt(v)+"%",text);return GUI.HorizontalSlider(new Rect(340,y+35,600,26),v,10,100);}
        void DrawTimeline(){
            Overlay();GUI.Label(new Rect(337,77,590,45),"Лента времени",title);
            Rect r=new Rect(337,136,605,413);float total=world.Checkpoints.Length*46+30;
            scroll=GUI.BeginScrollView(r,scroll,new Rect(0,0,582,total));
            for(int i=0;i<world.Checkpoints.Length;i++){
                var c=world.Checkpoints[i];if(Button(new Rect(0,i*46,570,43),c.chapter+" · "+c.title,smallButton)){Jump(i,false);Begin();}
            }
            GUI.EndScrollView();
            if(Button(new Rect(337,570,605,48),"Назад")){showTimeline=false;settingsOpen=true;}
        }
        void DrawStory(){
            Overlay();GUI.Label(new Rect(337,79,590,48),"Предыстория",title);
            GUI.Label(new Rect(337,145,596,330),"Артём живёт вместе с мамой в небольшой деревне. Он решил самостоятельно зарабатывать, развозя продукты и посылки. С самого простого велосипеда начинается его путь — через незнакомые улицы, лесные дороги и соседние деревни. Впереди новые знакомства, большие заказы и непростые решения.",text);
            if(Button(new Rect(337,559,605,48),"Назад"))showStory=false;
        }
        void OnDestroy(){if(world!=null)world.Dispose();}
        void OnApplicationPause(bool paused){if(paused&&world!=null)Save();}
        void OnApplicationQuit(){if(world!=null)Save();}
    }
}
