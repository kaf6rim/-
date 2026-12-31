// Injected only into Fogvale.World in the temporary test build. Terrain and
// starting conditions are synthetic. All movement, scans and hits remain live.
using System;
using static System.Math;
namespace Fogvale {
    public sealed partial class Army {
        internal static Army Study(string surface) {
            const int n=256;
            var cells=new Column[n*n];
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                int x=i-n/2,z=j-n/2;
                bool water=(surface=="channel"||surface=="river"||surface=="ford")&&x>=4&&x<=9&&
                    (surface=="river"||Abs(z)<=8);
                int ground=surface=="ridge"&&x==10&&Abs(z)<12?8:
                    surface=="hill"&&x>=16&&x<60&&Abs(z)<30?4:
                    surface=="downhill"&&x<=4&&Abs(z)<40?4:
                    water?(surface=="ford"?-1:-5):0;
                cells[j*n+i]=new Column(ground,Block.Grass,water:water?0:Column.Dry);
            }
            var w=new VoxelWorld(n,256,cells);
            var army=new Army(w);
            army.Battle=new Engagement(army);
            for(int side=0;side<2;side++){
                army.Battle.Intel[side]=new Recon(w);
                int x=side==0?-95:95;
                var lot=new Barrier(x,104,9,9,0,8);
                var gate=new Place(x,0,110);
                army.Map.Register(lot);
                army.Battle.Register(side,new Compound(Facility.Command,lot,0,gate,gate));
            }
            army.Missions=new MissionDirector(army);
            army.Works.WorkChanged+=army.Missions.SyncWorks;
            army.Battle.Observe();
            return army;
        }
    }
}
