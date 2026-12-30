using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public enum Block : byte { Grass,Dirt,CoarseDirt,Podzol,Moss,Clay,Sand,Gravel,Stone,Path,Wood=12,Cobble,Iron,Air=255 }
    public enum Cover : byte { None,Short,Tall,Fern,Litter,Dandelion,Poppy,Daisy,Cornflower }
}
