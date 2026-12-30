// Controlled river only. The game assembly does not contain these setup commands.
using System;

namespace Fogvale
{
    public sealed partial class Army
    {
        internal void OpenWorksFixture()
        {
            Battle = new Engagement(this);
            for (int side=0; side<2; side++)
            {
                int x = side == 0 ? -40 : 40;
                var at = new Place(x,World.Top(x,40),40);
                var lot = new Barrier(x,40,9,9,at.Y,8);
                Map.Register(lot);
                Battle.Register(side,new Compound(Facility.Command,lot,0,at,at));
                Battle.Intel[side] = new Recon(World);
            }
        }
    }
}
