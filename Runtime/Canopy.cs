using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Kare.Trio
{
    // CPU-readable for the fitted damage data and flexible mantlet only.
    // Bundle and three dye sets are shared. Never modify a shared source mesh.
    internal static class Loom
    {
        static AssetBundle bundle;
        static readonly Dictionary<string,Material> cloth=new Dictionary<string,Material>();
        static readonly Dictionary<string,Mesh> parts=new Dictionary<string,Mesh>();
        static readonly string[] palette={ "22291d 3e4c2b 607040 837c4a 56442c",
            "352d25 4c422d 786139 9a8155 645342",
            "40463e 818572 a3a791 bdc0ae 666d5f",
            "27291b 454c2a 61612f 927540 504127",
            "34251d 61442a 995e31 a88146 6b5737",
            "464537 7b7c69 bcb8a4 c3c4b0 71725c",
            "27291a 484f29 63683b 877548 554934",
            "352c24 564529 8b602e b39457 705438",
            "41483e 93917c abad9c c9c5ae 6a725f" };
        static T Asset<T>(string name) where T:Object {
            if(!bundle){
                using(var s=typeof(Loom).Assembly.GetManifestResourceStream("outfit.bytes"))
                using(var reader=new BinaryReader(s))
                    bundle=AssetBundle.LoadFromMemory(reader.ReadBytes(checked((int)s.Length)));
                if(!bundle)throw new InvalidDataException("Net bundle");
                MelonLogger.Msg("[Trio] Fitted net bundle loaded");
            }
            var value=bundle.LoadAsset<T>(name);
            if(!value)throw new InvalidDataException(name);
            return value;
        }
        internal static Mesh Piece(string id){
            if(!parts.TryGetValue(id,out var mesh))parts[id]=mesh=Asset<Mesh>(id);
            return mesh;
        }

        internal static Material Weave(string id,int season)
        {
            string name=id+" net "+season;
            if(cloth.TryGetValue(name,out var mat))return mat;
            int index=id=="T55AM"?0:id=="T55AMD"?1:2;
            int tile=index;
            var shader=Asset<Shader>("Twill");
            if(!shader.isSupported)throw new InvalidDataException(shader.name);
            var tex=Asset<Texture2D>("loom"+tile);
            string[] dye=palette[3*index+season].Split(' ');
            mat=new Material(shader){name=name,mainTexture=tex};
            cloth.Add(name,mat);
            for(int i=0;i<5;i++) {
                ColorUtility.TryParseHtmlString("#"+dye[i],out var c);
                mat.SetColor("_Thread"+i,c);
            }
            return mat;
        }
        internal static void Clear()
        {
            foreach(var p in cloth.Values)if(p)Object.Destroy(p);
            cloth.Clear();parts.Clear();
            if(bundle)bundle.Unload(true);
            bundle=null;
        }
    }

    internal sealed class Canopy
    {
        sealed class Section
        {
            internal string code;
            internal MeshFilter filter;
            internal MeshRenderer renderer;
            internal Mesh detailed,simple;
            internal Vector4 last,turn;
            internal Vector3 pivot,position,velocity,omega,lag,speed,twist,spin;
            internal Quaternion rotation;
            internal int frame;
            internal float phase;
            internal bool wind,ready,held;
            internal void Show(bool value)
            {
                if(!renderer)return;
                if(!value && wind){renderer.SetPropertyBlock(null);wind=false;}
                if(renderer.enabled!=value)renderer.enabled=value;
                if(renderer.forceRenderingOff==value)renderer.forceRenderingOff=!value;
            }
            internal void Release()
            {
                if(filter) Object.Destroy(filter.gameObject);
            }
        }
        readonly List<Section> sections=new List<Section>();
        readonly ExteriorRig rig;
        readonly Wardrobe look;
        readonly string pattern;
        readonly float phase;
        static readonly int Wind=Shader.PropertyToID("_Wind"),Prior=Shader.PropertyToID("_Prior");
        readonly MaterialPropertyBlock motion=new MaterialPropertyBlock();
        bool failed,low,hidden=true;
        int lastDye=-1;
        internal Canopy(ExteriorRig rig)
        {
            this.rig=rig;
            phase=(rig.root.GetInstanceID()&1023)*.006136f;
            pattern=rig.Variant.Key;
            look=Wardrobe.All[rig.Variant.Key];
        }
        void Mount(string code,string bone)
        {
            string name=pattern+"_"+code;
            Mesh full=Loom.Piece(name);
            Mesh simple=code=="M"?null:Loom.Piece(name+"_far");
            var node=rig[bone];
            var go=new GameObject(pattern+" field net "+code){layer=rig.root.gameObject.layer};
            node.Mount(go.transform,Vector3.zero);
            var p=new Section{code=code,detailed=full,simple=simple,pivot=node.pivot,
                filter=go.AddComponent<MeshFilter>(),renderer=go.AddComponent<MeshRenderer>()};
            sections.Add(p);
            p.Show(false);
            p.filter.sharedMesh=full;
            p.renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
            p.renderer.shadowCastingMode=ShadowCastingMode.TwoSided;
        }
        void Attach()
        {
            Mount("H","骨骼");
            Mount("T","bone_turret");
            Mount("B","bone_gun_barrel");
            MelonLogger.Msg("["+pattern+"] field net mounted sections="+sections.Count);
        }
        void Hide()
        {
            if(hidden)return;
            foreach(var p in sections)p.Show(false);
            hidden=true;
        }

        static readonly int Vane=Shader.PropertyToID("_Vane"),OldVane=Shader.PropertyToID("_OldVane"),
            Pole=Shader.PropertyToID("_Pole");

        // Closed-form damped response. Reuse one sample per section per
        // rendered frame, independent of cameras, physics ticks and FPS.
        static void Oscillate(ref Vector3 offset,ref Vector3 speed,Vector3 goal,float dt)
        {
            float step=11f*dt, loss=Mathf.Exp(-8f*dt);
            float c=Mathf.Cos(step)*loss, s=Mathf.Sin(step)*loss/11f;
            var x=offset-goal;
            offset=goal+(c+8f*s)*x+s*speed;
            speed=(c-8f*s)*speed-(185f*s)*x;
        }

        void Write(Section p,Vector4 air,Vector4 turn,bool hold)
        {
            motion.Clear();
            motion.SetVector(Prior,hold?air:p.last);
            motion.SetVector(OldVane,hold?turn:p.turn);
            motion.SetVector(Wind,air);
            motion.SetVector(Vane,turn);
            motion.SetVector(Pole,p.pivot);
            p.renderer.SetPropertyBlock(motion);
            p.last=air;
            p.turn=turn;
            p.held=hold;
        }

        void Air(Section p)
        {
            if(low)
            {
                if(p.wind)p.renderer.SetPropertyBlock(null);
                p.wind=false;
                return;
            }
            int frame=Time.frameCount;
            if(p.wind&&p.frame==frame)return;
            var pose=p.filter.transform;
            var point=pose.TransformPoint(p.pivot);
            var orientation=pose.rotation;
            var travel=point-p.position;
            float dt=Time.deltaTime;
            bool cold=!p.wind||frame!=p.frame+1||dt>.19f||travel.sqrMagnitude>16f||
                Mathf.Abs(Quaternion.Dot(orientation,p.rotation))<.951f;
            p.frame=frame;
            if(dt<=0f&&!cold)
            {
                if(!p.held)Write(p,p.last,p.turn,true);
                p.position=point;p.rotation=orientation;
                return;
            }

            if(cold)
            {
                p.velocity=p.omega=p.lag=p.speed=p.twist=p.spin=Vector3.zero;
                p.phase=Time.time*3.58f+phase;
                p.ready=false;
            }
            else
            {
                var change=orientation*Quaternion.Inverse(p.rotation);
                // Small-angle velocity in world space, safe across 0/360.
                var angular=new Vector3(change.x,change.y,change.z)*((change.w<0f?-2f:2f)/dt);
                var velocity=Vector3.ClampMagnitude(travel/dt,32f);
                if(!p.ready){p.velocity=velocity;p.omega=angular;p.ready=true;}
                float blend=1f-Mathf.Exp(-10f*dt);
                var accel=(p.velocity-velocity)*(blend/dt);
                var alpha=(p.omega-angular)*(blend/dt);
                p.velocity+=blend*(velocity-p.velocity);
                p.omega+=blend*(angular-p.omega);
                // Catch the slipstream at constant speed. Braking, hull turns,
                // turret slews and stops make separate transient folds.
                var drift=Vector3.ClampMagnitude(-.003f*p.velocity,.043f);
                var torque=Vector3.ClampMagnitude(-.025f*p.omega,.034f);
                Oscillate(ref p.lag,ref p.speed,Vector3.ClampMagnitude(accel*.009f+drift,.088f),dt);
                Oscillate(ref p.twist,ref p.spin,Vector3.ClampMagnitude(alpha*.015f+torque,.056f),dt);
                p.phase+=dt*(3.58f+Mathf.Min(4.8f,.27f*p.velocity.magnitude+p.omega.magnitude));
            }
            p.position=point;
            p.rotation=orientation;
            float t=p.phase;
            float gust=.86f+.18f*Mathf.Sin(.42f*t+phase)+.12f*Mathf.Sin(.73f*t);
            var breeze=new Vector3(.021f*Mathf.Sin(t)+.011f*Mathf.Cos(.61f*t),
                .007f*Mathf.Cos(.88f*t),.026f*Mathf.Sin(.81f*t+.51f)+.01f*Mathf.Cos(1.64f*t))*gust;
            var inv=Quaternion.Inverse(orientation);
            var local=inv*(breeze+p.lag);
            var yaw=inv*p.twist;
            float intensity=gust+Mathf.Min(.34f,p.lag.magnitude*3.5f+p.twist.magnitude*3f);
            Write(p,new Vector4(local.x,local.y,local.z,t),
                new Vector4(yaw.x,yaw.y,yaw.z,intensity),cold);
            p.wind=true;
        }
        internal void Step(bool inspect )
        {
            if(failed)return;
            try {
                if(inspect||!look.Visible){Hide();return;}
                var cam=GHPC.Camera.CameraManager.MainCam;
                float range=cam?(rig.root.position-cam.transform.position).sqrMagnitude:0;
                // Keep details when the player's optics magnify a remote vehicle.
                if(cam){
                    float zoom=Mathf.Clamp(cam.fieldOfView/48f,.18f,1.05f);
                    range*=zoom*zoom;
                }
                if(range>420f*420f){Hide();return;}
                low=range>(low?66f*66f:78f*78f);
                if(sections.Count==0)Attach();
                if(lastDye!=look.Dye){
                    var next=Loom.Weave(rig.Variant.Key,look.Dye);
                    foreach(var p in sections)p.renderer.sharedMaterial=next;
                    lastDye=look.Dye;
                }
                hidden=false;
                foreach(var p in sections) {
                    bool draw=true;
                    switch(p.code){
                        case "B":case "G":draw=look.Tube;break;
                    }
                    p.Show(draw);
                    if(!draw)continue;
                    Mesh mesh=low?p.simple:p.detailed;
                    if(p.filter.sharedMesh!=mesh)p.filter.sharedMesh=mesh;
                    Air(p);
                }
            }catch(Exception ex){
                failed=true;
                Release();
                MelonLogger.Warning("["+pattern+"] net unavailable "+ex);
            }
        }
        internal void Release()
        {
            foreach(var p in sections)p.Release();
            sections.Clear();
        }
    }
}
