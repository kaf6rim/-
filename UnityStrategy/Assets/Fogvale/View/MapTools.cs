using UnityEngine;

namespace Fogvale
{
    internal sealed class MapTools
    {
        readonly BattleSession session;
        internal MapTools(BattleSession session){
            this.session=session;
        }

        internal LineRenderer cursor;
        internal bool edit;
        internal Block brush=Block.Dirt;
        internal int brushRadius;
        internal Vector3Int selected;
        internal bool hovering;
        internal string notice="";
        static readonly int[] path={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
        internal void Preview(Vector3Int cell)
        {
            float half=brushRadius+.512f;
            var center=(Vector3)cell+Vector3.up*.5f;
            for(int i=0;i<path.Length;i++){
                int j=path[i];
                cursor.SetPosition(i,center+new Vector3((j&1)==0?-half:half,(j&2)==0?-.512f:.512f,(j&4)==0?-half:half));
            }
            cursor.widthMultiplier=Mathf.Clamp(session.Rig.Distance*.0012f,.022f,.25f);
        }
        public int Paint(Vector3Int cell,bool add,int radius)
        {
            int count=0;
            for(int dz=-radius;dz<=radius;dz++) for(int dx=-radius;dx<=radius;dx++){
                int x=cell.x+dx,z=cell.z+dz;
                if(session.Troops.Protected(x,z))continue;
                if(add&&session.Troops.Units.Exists(u=>!u.Spec.Air&&u.Position.Overlaps(x,z,u.Spec.Radius+.04)&&
                    u.Position.Y<cell.y+1&&u.Position.Y+u.Spec.Height>cell.y))continue;
                if(add?session.World.Fill(x,cell.y,z,brush):session.World.Dig(x,cell.y,z)) count++;
            }
            return count;
        }
    }
}
