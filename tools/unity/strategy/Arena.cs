// Injected only into the temporary World fixture used for controlled duels.
using System;
using System.Linq;
using static System.Math;

namespace Fogvale {
    public sealed partial class Army {
        internal static Army Arena(bool economy){
            const int size=192;
            var cells=Enumerable.Repeat(new Column(0,Block.Grass),size*size).ToArray();
            var w=new VoxelWorld(size,512,cells);
            if(economy){
                var a=new CampPlan.Site(-63,9,true,1,1,0,0,0);
                var b=new CampPlan.Site(63,9,false,-1,1,0,0,0);
#if STRATEGY
                w=new VoxelWorld(size,512,cells,camps:new CampPlan(a,b,Array.Empty<(int,int)>(),0,0));
                w.Camps.Mines.Add(new Place(-69,0,-13));w.Camps.Mines.Add(new Place(69,0,-13));
                w.Camps.Mines.Add(new Place(-23,0,-15));w.Camps.Mines.Add(new Place(23,0,-15));
#else
                w=new VoxelWorld(size,512,cells,camps:new CampPlan(a,b,Array.Empty<(int,int)>(),0,0));
#endif
            }
            var army=new Army(w);
            army.Battle=new Engagement(army);
            for(int s=0;s<2;s++){
                int dir=s==0?-1:1;
                if(economy){
                    army.FixturePost(s,Facility.Command,54*dir,0);
                    army.FixturePost(s,Facility.Arsenal,69*dir,0);
                    army.FixturePost(s,Facility.Quarters,69*dir,13);
                    army.FixturePost(s,Facility.Depot,54*dir,16);
                    army.FixturePost(s,Facility.Extractor,69*dir,-13);
                    army.FixturePost(s,Facility.MachineGun,40*dir,-5);
                    army.FixturePost(s,Facility.MachineGun,40*dir,5);
                    for(int n=0;n<5;n++)army.Spawn(Roster.worker,new Place((45+n*2)*dir,0,-14),PI/2,s);
                }else army.FixturePost(s,Facility.Command,74*dir,72);
                army.Battle.Intel[s]=new Recon(w);
            }
            army.Battle.Observe();
            return army;
        }
        internal Post FixturePost(int side,Facility kind,int x,int z){
#if STRATEGY
            int half=TrialRules.Buildings[kind].Half;
#else
            int half=TrialRules.Buildings[(int)kind].Half;
#endif
            var lot=new Barrier(x,z,2*half+1,2*half+1,0,kind==Facility.MachineGun?2:9);
            var gate=new Place(x-Sign(x)*(half+2),0,z);
            Map.Register(lot);
            return Battle.Register(side,new Compound(kind,lot,0,gate,gate));
        }
    }
}
