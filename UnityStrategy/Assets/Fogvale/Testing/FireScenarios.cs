namespace Fogvale
{
    using System;
    using static System.Math;

    // Headless and Windows checks construct separate matches. No gameplay-only
    // switches, shared roster edits, graph bypasses or frame-clock injection.
    internal static class FireScenarios
    {
        static Army Range(int hill=0,bool wall=false){
            const int n=192;
            var cells=new Column[n*n];
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                int x=i-n/2,z=j-n/2;
                int h=wall&&x==10&&Abs(z)<12?3:
                    x>=-4&&x<=4&&Abs(z)<10?hill:0;
                cells[j*n+i]=new Column(h,Block.Grass);
            }
            var a=new CampPlan.Site(-64,61,true,1,1,0,0,0);
            var b=new CampPlan.Site(64,61,false,-1,1,0,0,0);
            var road=new (int,int)[13];
            for(int i=0;i<road.Length;i++)road[i]=(i*8-48,0);
            var layout=new CampPlan(a,b,road,0,road.Length-1);
            var army=new Army(new VoxelWorld(n,256,cells,camps:layout));
            army.DeployRules();
            return army;
        }

        static void ContactTest(Action<string,bool,string> check,int hill,bool wall){
            var a=Range(hill,wall);
            var type=TrialRules.Find("rifle");
            var u=a.Spawn(type.Spec,new Place(0,hill,0),PI/2,0);
            int start=wall?18:24;
            var target=a.Spawn(Roster.worker,new Place(start,0,0),0,1);
            int hp=target.Hp;
            a.Battle.Observe();
            bool seen=a.Battle.Visible(0,start,0);
            var r=new MissionRequest{Kind=MissionKind.Guard,A=new Place(-32,0,-12),B=new Place(32,0,12)};
            r.Counts[type]=1;
            var m=a.Missions.Submit(0,r,out string text);
            double entry=-1;
            for(int i=0;i<160&&target.Hp==hp;i++){
                a.Works.Tick();
                if(entry<0&&u.Position.Distance(target.Position)<=type.Gun.Range)entry=a.Works.Time;
            }
            string info=$"h={hill} visible={seen} start={start} range={type.Gun.Range} travel={u.Travel:F2} entered={entry:F2} hp={hp}->{target.Hp} t={a.Works.Time:F2}";
            if(m==null)info+=" "+text;
            if(!wall){
                check("approach-outside-range",m!=null&&seen&&start>type.Gun.Range&&u.Travel>4&&entry>0,info);
                check("shoot-in-range",entry>0&&target.Hp<hp&&a.Works.Time<8,info);
            }else if(hill==0)check("ridge-occlusion",m!=null&&!seen&&target.Hp==hp,info);
            else check("elevated-line-of-fire",m!=null&&seen&&target.Hp<hp,info);
        }

        static void Sortie(Action<string,bool,string> check,int intensity,bool second){
            var a=Range();
            var type=Array.Find(TrialRules.Units,t=>t.BombWeapon!=null);
            var u=a.Spawn(type.Spec,new Place(-35,0,0),PI/2,0);
            if(second){
                // Distinct fixture-only equipment definition with a secondary
                // HE weapon. No static unit definition is modified.
                var s=new UnitSpec{Key="fixture-strike",Name="试验载机",Mobile=true,Air=true,Ammo=u.Spec.Ammo};
                u.Type=new Troop(s,type.Level,type.Armor,type.Health,type.Cost,type.Seconds,
                    type.Pop,type.Sight,null,second:type.BombWeapon);
            }
            var target=a.Spawn(Roster.worker,new Place(0,0,0),0,1);
            a.Battle.Observe();
            var r=new MissionRequest{Kind=MissionKind.Bomb,A=new Place(-10,0,-10),B=new Place(10,0,10),Intensity=intensity,Ammo=3};
            r.UnitIds.Add(u.Id);
            if(intensity==1&&!second){
                var hidden=r.Copy();
                hidden.A=hidden.B=new Place(81,0,-80);
                bool visible=a.Battle.Visible(0,81,-80);
                var denied=a.Missions.Submit(0,hidden,out string why);
                check("bomb-visibility",!visible&&denied==null&&u.MissionId==0,why);
                var invalid=r.Copy();invalid.Ammo=u.Ammo+1;
                check("bomb-stock",a.Missions.Submit(0,invalid,out string stock)==null,stock);
            }
            int before=u.Ammo;
            var m=a.Missions.Submit(0,r,out string text);
            int shots=0,last=before,spent=0,refill=0;
            bool actual=true;
            double lastTime=-100,finished=-1;
            long previous=-1;
            for(int step=0;step<1200&&m!=null;step++){
                a.Works.Tick();
                foreach(var round in a.Battle.Rounds){
                    if(round.Source.RefId!=u.Id||round.ShotId==previous)continue;
                    previous=round.ShotId;
                    var gun=u.Type.BombWeapon;
                    actual&=round.Type==Fire.HE&&round.Target.RefId==0&&round.Damage==gun.Damage&&
                        round.Radius==gun.Radius&&round.To.Distance(MissionDirector.BombPoint(r,shots))<.001&&
                        a.Battle.Visible(0,round.To.I,round.To.J)&&a.Works.Time-lastTime+.0001>=gun.Delay;
                    lastTime=a.Works.Time;shots++;
                }
                refill+=u.Ammo-last+m.SpentAmmo-spent;spent=m.SpentAmmo;last=u.Ammo;
                if(m.Terminal&&finished<0)finished=a.Works.Time;
                if(finished>0&&a.Works.Time>finished+6)break;
            }
            string info=$"spread={intensity} source={u.Type.Spec.Key} shots={shots} spent={spent} ammo={before}->{u.Ammo} reload={refill} hp={target.Hp} time={finished:F2} {m?.Status??text}";
            check(second?"alternative-secondary-HE":"bomb-intensity-"+intensity,
                m!=null&&m.State==MissionState.Completed&&actual&&target.Hp==0&&shots==r.Ammo&&spent==r.Ammo&&
                u.Ammo==before-r.Ammo+refill&&u.MissionId==0&&!u.BombRun,info);
        }

        internal static void Run(Action<string,bool,string> check){
            int armed=0,bad=0;
            foreach(var t in TrialRules.Units){
                if(t.Gun==null&&t.Second==null)continue;
                armed++;
                if(t.Sight<=Max(t.Gun?.Range??0,t.Second?.Range??0))bad++;
            }
            check("all-weapon-sight",armed>0&&bad==0,$"armed={armed}/{TrialRules.Units.Length} invalid={bad}");
            ContactTest(check,0,false);
            ContactTest(check,0,true);
            ContactTest(check,4,true);
            for(int n=1;n<=3;n++)Sortie(check,n,false);
            Sortie(check,1,true);
        }
    }
}
