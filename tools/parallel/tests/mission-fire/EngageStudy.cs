// Measure actual transitions from faction observation through movement to launch.
// This is a controlled simulation, not a rendering or a human play test.
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using Fogvale;
using static System.Math;

sealed class EngageStudy : ActionJournal {
    readonly Army a;
    double Time=>a.Works.Time;
    readonly List<(double time,Place point,int source,int target,double damage,double radius)> shots=new();
    int impacts,explosions;
    EngageStudy(string surface="level"){a=Army.Study(surface);a.Journal=this;}

    public override void Emit(string kind,int side,params object[] fields){
        T Read<T>(string key){
            for(int i=0;i<fields.Length;i+=2)if((string)fields[i]==key)return (T)fields[i+1];
            throw new ArgumentException(key);
        }
        if(kind=="shot"&&side==0)shots.Add((Time,Read<Place>("to"),Read<int>("source"),
            Read<int>("target"),Read<double>("damage"),Read<double>("radius")));
        if(kind=="impact"&&side==0)impacts++;
        if(kind=="explosion"&&side==0)explosions++;
    }

    Unit Add(Troop t,int x,int z,int side=0,double yaw=PI/2)=>
        a.Spawn(t.Spec,new Place(x,a.World.Top(x,z),z),yaw,side);
    static void Require(bool good,string what){
        if(!good)throw new InvalidOperationException(what);
    }
    static Troop Vary(Troop t,int sight,Weapon primary,Weapon secondary)=>
        new Troop(t.Spec,t.Level,t.Armor,t.Health,t.Cost,t.Seconds,t.Pop,sight,primary,t.Seats,t.Load,secondary);

    static void Row(TextWriter w,params object[] values)=>
        w.WriteLine(string.Join(",",values.Select(v=>v is double d?d.ToString("0.###"):v.ToString())));

    bool Engage(TextWriter w,Troop t,string terrain,string profile,int start,bool moving=false){
        var attacker=Add(t,0,0);
        double range=Max(t.Gun.Range,t.Second?.Range??0);
        int sight=profile=="edge"?(int)Ceiling(range)+1:
            profile=="extended"?t.Sight+(int)Ceiling(2*TrialRules.VisionInterval*t.Spec.Speed):t.Sight;
        if(sight!=t.Sight)attacker.Type=Vary(t,sight,t.Gun,t.Second);
        bool airOnly=(t.Gun.Targets&Targets.Land)==0;
        var target=Add(TrialRules.Find(airOnly?"spotter":"worker"),start,0,1,0);
        if(moving)a.MoveInternal(target,new Place(start,0,24));
        var request=new MissionRequest{Kind=MissionKind.Guard,A=new Place(-78,0,-48),B=new Place(78,0,48)};
        request.Counts[attacker.Type]=1;
        a.Battle.Observe();
        var mission=a.Missions.Submit(0,request,out string info);
        Require(mission!=null,info+":"+t.Spec.Key);
        double discovery=-1,enter=-1,discoverDistance=-1,maxIdle=0,idle=0,firstMove=-1;
        var old=attacker.Position;
        var clock=Stopwatch.StartNew();
        for(int i=0;i<=400;i++){
            bool seen=a.Battle.Visible(0,target.Position.I,target.Position.J);
            double d=attacker.Position.Distance(target.Position);
            if(seen&&discovery<0){discovery=Time;discoverDistance=d;}
            if(seen&&d<=range&&enter<0)enter=Time;
            if(old.Distance(attacker.Position)>.002){
                idle=0;
                if(firstMove<0)firstMove=Time;
            }else if(i>0&&seen&&d>range){idle+=Engineering.Tick;maxIdle=Max(idle,maxIdle);}
            else idle=0;
            old=attacker.Position;
            if(shots.Count>0||i==400)break;
            a.Works.Tick();
        }
        clock.Stop();
        double shot=shots.Count>0?shots[0].time:-1;
        Row(w,t.Spec.Key,terrain,moving?"moving":airOnly?"orbit":"fixed",profile,t.Sight,sight,
            t.Gun.Range,t.Second?.Range??0,start,discovery,discoverDistance,firstMove,enter,
            enter>=0&&discovery>=0?enter-discovery:-1,shot,shot>=0&&discovery>=0?shot-discovery:-1,maxIdle,
            attacker.Plans,attacker.Travel,target.Travel,mission.State,mission.Reason,
            clock.Elapsed.TotalMilliseconds,Time);
        w.Flush();
        return shot>=0&&discovery>=0&&enter>=0;
    }

    void Strike(TextWriter w,int intensity,bool secondary,bool cancel=false){
        var type=TrialRules.Units.Single(t=>t.BombWeapon!=null);
        var u=Add(type,-35,0);
        if(secondary){
            var copy=type.Spec.Copy();copy.Key="study-other";copy.Name="试验载机";
            u.Type=new Troop(copy,type.Level,type.Armor,type.Health,type.Cost,type.Seconds,type.Pop,
                type.Sight,null,second:type.BombWeapon);
        }
        var enemy=Add(TrialRules.Find("worker"),0,0,1);
        var witness=Add(TrialRules.Find("worker"),12,-10,1);
        a.Battle.Observe();
        var r=new MissionRequest{Kind=MissionKind.Bomb,A=new Place(-10,0,-10),B=new Place(10,0,10),
            Intensity=intensity,Ammo=3};
        r.UnitIds.Add(u.Id);
        var invalid=r.Copy();invalid.Ammo=u.Ammo+1;
        Require(a.Missions.Submit(0,invalid,out _)==null,"Overcommitted magazine");
        invalid=r.Copy();invalid.A=invalid.B=new Place(87,0,-84);
        Require(a.Missions.Submit(0,invalid,out _)==null,"Accepted blind strike");
        var m=a.Missions.Submit(0,r,out string reason);
        Require(m!=null,reason);
        int initial=u.Ammo;
        int reloads=0,last=initial,spent=0;
        double terminal=-1;
        for(int i=0;i<1200;i++){
            a.Works.Tick();
            reloads+=u.Ammo-last+(m.SpentAmmo-spent);last=u.Ammo;spent=m.SpentAmmo;
            if(cancel&&!m.Terminal&&m.SpentAmmo>0)Require(a.Missions.Cancel(0,m.Id,out _),"Cancel failed");
            if(m.Terminal&&terminal<0)terminal=Time;
            if(terminal>0&&Time>terminal+7)break;
        }
        Row(w,intensity,u.Type.Spec.Key,cancel,m.State,terminal,initial,m.SpentAmmo,reloads,u.Ammo,shots.Count,
            impacts,explosions,enemy.Hp,witness.Hp,m.Result);
        w.Flush();
        int expected=cancel?1:r.Ammo;
        Require(m.State==(cancel?MissionState.Cancelled:MissionState.Completed),m.Status);
        Require(shots.Count==expected&&m.SpentAmmo==expected&&impacts==expected&&explosions==expected,
            "Extra or missing bombs");
        Require(u.MissionId==0&&!u.BombRun&&enemy.Hp==0&&witness.Hp>0,"Release or effects");
        for(int i=0;i<shots.Count;i++){
            var s=shots[i];var gun=type.BombWeapon;
            Require(s.target==0&&s.source==u.Id&&s.point.Distance(MissionDirector.BombPoint(r,i))<1e-6,
                "Preview and launch disagree");
            Require(s.damage==gun.Damage&&s.radius==gun.Radius,"Changed explosive values");
            if(i>0)Require(s.time-shots[i-1].time+.0001>=gun.Delay,"Bypassed delay");
        }
    }

    // Paired fixed-step wall times include navigation, sensing, and both sides'
    // combat. They do not contain rendering or Windows input overhead.
    void Profile(TextWriter w,string scenario,int sample){
        var type=scenario=="patrol"?TrialRules.Find("car"):scenario=="strike"?
            TrialRules.Units.Single(t=>t.BombWeapon!=null):TrialRules.Find("rifle");
        bool engaging=scenario=="engage"||scenario=="engage-unassigned";
        bool assigned=scenario!="idle"&&scenario!="engage-unassigned";
        int count=scenario=="patrol"?12:scenario=="strike"?6:64;
        int enemies=engaging?48:0;
        for(int i=0;i<count;i++){
            int x=type.Spec.Air?-35-i:scenario=="patrol"?-22+(i%4)*6:-10+i%8;
            int z=scenario=="patrol"?-8+(i/4)*7:-7+(i/8)*2;
            Add(type,x,z);
        }
        for(int i=0;i<enemies;i++)Add(TrialRules.Find("worker"),21+i%4,-11+i/4*2,1);
        a.Battle.Observe();
        var request=new MissionRequest{
            Kind=scenario=="strike"?MissionKind.Bomb:MissionKind.Guard,
            A=new Place(-16,0,-12),B=new Place(24,0,12),Ammo=12,Intensity=1
        };
        request.Counts[type]=count;
        var watch=Stopwatch.StartNew();
        Mission task=null;
        if(assigned){
            task=a.Missions.Submit(0,request,out string reason);
            Require(task!=null,reason);
        }
        double submit=watch.Elapsed.TotalMilliseconds;
        double[] ms=new double[300];
        int decisions=0;
        for(int i=0;i<ms.Length;i++){
            var prior=task?.NextDecision??0;
            watch.Restart();
            a.Works.Tick();
            watch.Stop();ms[i]=watch.Elapsed.TotalMilliseconds;
            if(task!=null&&prior!=task.NextDecision)decisions++;
        }
        Array.Sort(ms);
        Row(w,scenario,sample,count,enemies,ms.Length,Time,decisions,submit,ms.Average(),
            ms[(int)(ms.Length*.95)-1],ms.Last(),shots.Count,a.Units.Sum(u=>u.Plans),task?.Status??"");
        w.Flush();
    }

    public static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string dir=args[0];
        using var w=File.CreateText(Path.Combine(dir,"engage.csv"));
        w.WriteLine("unit,terrain,target,profile,baseSight,actualSight,primaryRange,secondaryRange,start,discovery,discoverDistance,firstMove,enter,approach,firstShot,untilShot,maxVisibleIdleOutOfRange,plans,travel,targetTravel,state,reason,wallMs,simSeconds");
        var all=TrialRules.Units.Where(t=>t.Gun!=null||t.Second!=null).ToArray();
        int n=0,moving=0;
        foreach(var t in all){
            Require(t.Sight>Max(t.Gun.Range,t.Second?.Range??0),"Insufficient sight "+t.Spec.Key);
            int d=(int)Floor((t.Gun.Range+t.Sight)/2);
            foreach(var p in new[]{"production","edge","extended"}){
                bool fired=new EngageStudy().Engage(w,t,"level",p,d);
                if(p=="production"&&fired)n++;
            }
            if(new EngageStudy().Engage(w,t,"level","production",d,true))moving++;
        }
        var rifle=TrialRules.Find("rifle");
        foreach(var terrain in new[]{"ridge","hill","downhill","ford","channel","river"})
            new EngageStudy(terrain).Engage(w,rifle,terrain,"production",24);
        Console.WriteLine($"Armed={all.Length} / {TrialRules.Units.Length}; baseline opens fire={n}");
        using var b=File.CreateText(Path.Combine(dir,"strike.csv"));
        b.WriteLine("intensity,key,cancel,state,terminalSec,initial,spent,reloaded,remaining,shots,impacts,explosions,centerHp,witnessHp,result");
        foreach(int intensity in new[]{1,2,3})new EngageStudy().Strike(b,intensity,false);
        new EngageStudy().Strike(b,1,true);
        new EngageStudy().Strike(b,2,false,true);
        int errors=0;
        using var checks=File.CreateText(Path.Combine(dir,"scenarios.txt"));
        FireScenarios.Run((key,ok,value)=>{
            string row=$"{key} {(ok?"PASS":"FAIL")} {value}";
            checks.WriteLine(row);checks.Flush();Console.WriteLine(row);
            if(!ok)errors++;
        });
        Require(errors==0,"Scenario failure");
        Require(n==all.Length&&moving==all.Length,"Nominal firing failed in at least one case");
        using var timings=File.CreateText(Path.Combine(dir,"metrics.csv"));
        timings.WriteLine("scenario,sample,units,enemies,ticks,seconds,missionUpdates,submitMs,meanMs,p95Ms,maxMs,shots,plans,status");
        foreach(int sample in new[]{1,2,3})
            foreach(string name in new[]{"idle","deploy","engage-unassigned","engage","patrol","strike"})
                new EngageStudy().Profile(timings,name,sample);
        Console.WriteLine("PASS real simulation, all production weapons, 3 dispersion patterns, alternate HE, cancellation and overrun");
    }
}
