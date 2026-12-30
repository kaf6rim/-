using UnityEngine;
using UnityEngine.Rendering;

namespace Fogvale
{
    // Persistent world-space particle buffers. Simulation events may arrive
    // many times before the next render, so all emitters share a frame budget.
    public sealed partial class ArmyView
    {
        readonly ParticleSystem[] fx=new ParticleSystem[5];
        readonly int[] caps={610,310,42,68,70};
        readonly System.Random dice=new System.Random(501);
        int budget=220;
        public int Peak {get;private set;}
        public int Alive {get;private set;}
        public int Splashes, Chips, Bursts;
        public bool EffectsOn=true;
        Camera eye;
        public MapCamera RigView;
        Vector3 DetailEye=>RigView?.Strategy==true?RigView.Focus+Vector3.up*RigView.Span:eye.transform.position;
        float Next(float min,float max)=>Mathf.Lerp(min,max,(float)dice.NextDouble());
        void InitEffects(){
            var shader=Resources.Load<Shader>("FieldParticle");
            var names=new[]{"Fragments","Vapour","Flash","Wave","Foam"};
            for(int i=0;i<fx.Length;i++){
                var go=new GameObject(names[i]);go.transform.SetParent(root,false);
                var ps=fx[i]=go.AddComponent<ParticleSystem>();
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;
                main.playOnAwake=false;main.loop=false;main.duration=4;
                main.maxParticles=caps[i];main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                main.gravityModifier=i==0?1.4f:0;main.startSpeed=0;
                var emission=ps.emission;emission.enabled=false;
                var shape=ps.shape;shape.enabled=false;
                var alpha=ps.colorOverLifetime;alpha.enabled=true;
                var gradient=new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(i==0?1:.66f,i==0?.7f:.31f),new GradientAlphaKey(0,1)});
                alpha.color=gradient;
                var scale=ps.sizeOverLifetime;scale.enabled=true;
                scale.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,i==0?1:.22f,1,i==0?.44f:1));
                var renderer=go.GetComponent<ParticleSystemRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                renderer.renderMode=i==0?ParticleSystemRenderMode.Mesh:i==3?ParticleSystemRenderMode.HorizontalBillboard:ParticleSystemRenderMode.Billboard;
                if(i==0)renderer.applyActiveColorSpace=false; // Fragment RGB stores a tile id and two UV offsets.
                if(i==0)renderer.mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                renderer.maxParticleSize=.7f;
                var mat=Own(new Material(shader));mat.SetFloat("_Mode",i);renderer.sharedMaterial=mat;
                ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(369+i);
                ps.Simulate(0,false,true,false);
            }
            army.Signal+=Effect;army.World.BlockChanged+=Excavated;
        }
        void AdvanceEffects(float dt){
            Alive=0;
            for(int i=0;i<fx.Length;i++){
                if(fx[i].particleCount>0)fx[i].Simulate(Mathf.Min(.1f,dt),false,false,false);
                Alive+=fx[i].particleCount;
            }
            Peak=Mathf.Max(Peak,Alive);
            budget=VisualQuality.Detail==0?86:VisualQuality.Detail==1?220:320;
        }
        void Puff(int mode,Vector3 at,Vector3 velocity,Color color,float size,float seconds,int tile=1){
            if(budget<=0||fx[mode].particleCount>=caps[mode])return;
            budget--;
            if(mode==0)color=new Color32((byte)(tile*8+4),(byte)dice.Next(255),(byte)dice.Next(255),255);
            var emit=new ParticleSystem.EmitParams{position=at,velocity=velocity,startColor=color,startSize=size,
                startLifetime=seconds,rotation=mode==3?0:Next(0,180),angularVelocity=mode==3?0:Next(-125,125)};
            fx[mode].Emit(emit,1);
        }
        float Density(Vector3 p,float scale){
            if(!EffectsOn||budget<=0||eye==null)return 0;
            var screen=eye.WorldToViewportPoint(p);
            if(screen.z<=0||screen.x<-.15f||screen.x>1.15f||screen.y<-.15f||screen.y>1.15f)return 0;
            float fraction=scale/(eye.orthographic?eye.orthographicSize:screen.z*Mathf.Tan(eye.fieldOfView*.00872665f));
            if(fraction<.003)return 0;
            return Mathf.Clamp(fraction*28,.15f,1)*(VisualQuality.Detail==0?.55f:VisualQuality.Detail==1?1:1.27f);
        }
        static Color Pigment(Block b)=>b switch {
            Block.Stone or Block.Cobble=>new Color(.48f,.5f,.52f),
            Block.Gravel=>new Color(.59f,.56f,.5f),Block.Sand=>new Color(.92f,.76f,.49f),
            Block.Wood=>new Color(.72f,.48f,.21f),Block.Iron=>new Color(.58f,.64f,.65f),
            Block.Grass or Block.Moss=>new Color(.43f,.57f,.21f),_=>new Color(.61f,.4f,.228f)
        };
        Vector3 Ray(float radius,float lift){
            float a=Next(0,6.283f);
            return new Vector3(Mathf.Cos(a)*radius,lift,Mathf.Sin(a)*radius);
        }
        void Scatter(Vector3 p,Block b,int count,float force,bool fill=false){
            bool stone=b==Block.Stone||b==Block.Gravel||b==Block.Cobble;
            for(int i=0;i<count&&budget>0;i++){
                var v=Ray(Next(.48f,2.8f),fill?Next(.05f,1):Next(1.3f,4.1f))*force;
                var pos=p+Ray(Next(.04f,.41f),fill?.24f:Next(0,.15f));
                float size=b==Block.Sand?.074f:stone?.202f:b==Block.Wood?.119f:.144f;
                int layer=b==Block.Air?1:(int)b;
                if(b==Block.Grass&&i%3==0)layer=(int)Block.Dirt;
                Puff(0,pos,v,Color.white,size*Next(.65f,1.36f),fill?.31f:Mathf.Clamp(v.y*.146f+.1f,.23f,1.16f),layer);
                Chips++;
            }
        }
        void Dust(Vector3 p,Block b,int n,float size){
            for(int i=0;i<n&&budget>0;i++){
                var col=Color.Lerp(Pigment(b==Block.Grass||b==Block.Moss?Block.Dirt:b),new Color(.83f,.759f,.62f),.44f);col.a=.44f;
                Puff(1,p+Ray(Next(.1f,.45f),.1f),Ray(Next(.36f,1.55f),Next(.45f,1.22f)),col,Next(.8f,1.8f)*size,Next(.47f,1.04f)*size);
            }
        }
        void Trail(Vector3 p,Transform model,bool vehicle,float track,float wheelbase,float travel){
            if(eye==null||(p-DetailEye).sqrMagnitude>57*57||Density(p,.47f)<.29f)return;
            float side=((int)(travel*1.3f)&1)==0?-1:1;
            Vector3 origin=p-model.forward*(vehicle?wheelbase*.43f:.18f)+model.right*(vehicle?track*.43f:.14f)*side;
            int x=Mathf.RoundToInt(origin.x),z=Mathf.RoundToInt(origin.z);
            var b=army.World.At(x,Mathf.FloorToInt(origin.y-.14f),z,true);
            if(b==Block.Air||b==Block.Iron||b==Block.Wood||b==Block.Stone)return;
            if(vehicle||b==Block.Sand||b==Block.Dirt)Dust(origin,b,vehicle?2:1,vehicle?.72f:.37f);
            for(int j=0;j<(vehicle?3:1);j++)
                Puff(0,origin+Vector3.up*.06f,Ray(.36f,Next(.67f,1.53f))-model.forward*.83f,Color.white,Next(.045f,.105f),.23f,(int)b);
        }
        void Excavated(int x,int y,int z,Block from,Block to){
            if(army.Battle!=null&&(ReconDisplay.Mode!=0||!army.Battle.Visible(army.Battle.Active,x,z)))return;
            bool fill=to!=Block.Air;
            var p=new Vector3(x,y+1.024f,z);
            float f=Density(p,1);if(f==0)return;
            var mat=fill?to:from;
            Scatter(p,mat,Mathf.CeilToInt(f*(mat==Block.Sand?22:14)),fill?.73f:1,fill);
            Dust(p,mat,Mathf.CeilToInt(f*(mat==Block.Sand?9:5)),1);
            var water=army.World.WaterTop(x,z);
            if(water!=Column.Dry&&Mathf.Abs((float)water-p.y)<1.25f)Spray(new Vector3(x,(float)water,z),.78f,f);
        }
        void Spray(Vector3 p,float s,float f){
            Splashes++;
            Puff(3,p+Vector3.up*.048f,Vector3.zero,new Color(.71f,.94f,.99f,.88f),s*3.1f,.89f);
            for(int k=0;k<8*s*f&&budget>0;k++)
                Puff(4,p+Ray(Next(.04f,.73f)*s,.054f),Ray(.48f,Next(.055f,.35f)),new Color(.8f,.94f,1,.91f),Next(.145f,.38f),Next(.36f,.8f));
            for(int i=0;i<18*s*f&&budget>0;i++){
                var v=Ray(Next(.9f,2.8f),Next(1.75f,4.1f))*Mathf.Sqrt(s);
                Puff(0,p+Ray(.17f*s,.09f),v,Color.white,Next(.096f,.18f)*Mathf.Sqrt(s),v.y*.15f+.05f,20);
            }
        }
        void Effect(Feedback evt){
            if(army.Battle!=null&&(ReconDisplay.Mode!=0||!army.Battle.Visible(army.Battle.Active,evt.At.I,evt.At.J)))return;
            var p=V(evt.At);float s=evt.Scale,f=Density(p,s);
            if(f<=0)return;
            var b=evt.Material;
            switch(evt.Kind){
                case Cue.Splash: Spray(p,s,f);break;
                case Cue.Leaves:
                    for(int i=0;i<17*f&&budget>0;i++){
                        Puff(0,p+Ray(Next(1.16f,2.8f),Next(-1.23f,.46f)),Ray(1.26f,Next(.5f,2.4f)),Color.white,Next(.142f,.31f),Next(.58f,1.18f),18);
                    }
                    break;
                case Cue.Fall: case Cue.Crack:
                    Scatter(p,b,(int)(18*f),1.12f);Dust(p,Block.Dirt,(int)(10*f),1.43f);break;
                case Cue.Strike:
                    Puff(2,p+Vector3.up*.24f,Vector3.zero,new Color(1,.78f,.34f),1.38f,.17f);
                    Scatter(p,b,(int)(10*f),.84f);Dust(p,b,(int)(6*f),.8f);break;
                case Cue.Blast:
                    Bursts++;s=Mathf.Clamp(s,.65f,6);
                    Puff(2,p+Vector3.up*.4f,Vector3.up*1.2f,new Color(1,.76f,.25f),s*2.33f,.245f);
                    Puff(3,p+Vector3.up*.17f,Vector3.zero,new Color(1,.85f,.56f,.68f),s*3.92f,.42f);
                    for(int i=0;i<12*f*s&&budget>0;i++){
                        var v=Ray(Next(.28f,1.52f),Next(.38f,1.21f))*s;
                        var c=i%3==0?new Color(.92f,.67f,.39f,.57f):new Color(.263f,.235f,.204f,.74f);
                        Puff(1,p+v*.32f,v*.74f,c,s*Next(.86f,1.56f),Next(1.1f,2.54f));
                        if(i%4==0)Puff(2,p+v*.31f,v*1.78f,new Color(1,.454f,.092f,.93f),s*Next(.39f,.84f),Next(.24f,.46f));
                    }
                    Scatter(p,b,(int)(17*s*f),Mathf.Sqrt(s)*1.38f);Dust(p,b,(int)(9*s*f),1.86f);
                    break;
            }
        }
    }
}
