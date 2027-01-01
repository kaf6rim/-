using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Fogvale;
using R = Fogvale.TrialRules;

// Compiled with the same World sources as the Windows player, outside Unity.
public sealed class DesignTables
{
    readonly StringBuilder text = new StringBuilder();
    static readonly Grade[] Grades = (Grade[])Enum.GetValues(typeof(Grade));
    const string Empty = "—";
    static string Cell(object value) => value switch {
        null => Empty,
        double n => n.ToString("0.####", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };
    void Line(string s = "") => text.Append(s).Append('\n');
    void Row(params object[] cells) => Line("| " + string.Join(" | ", cells.Select(Cell)) + " |");
    void Header(string titles)
    {
        string[] columns = titles.Split(' ');
        Line();
        Row(columns);
        Row(columns.Select(_ => "---").ToArray());
    }
    void Section(string title)
    {
        Line();
        Line("## " + title);
        Line();
    }
    static Post Site(Facility kind) =>
        new Post(0, 1, new Compound(kind, default, 0, default, default));
    static string Band(Func<Grade, int> value) => string.Join(" / ", Grades.Select(value));
    static string Target(Targets mask) => mask switch {
        Targets.Land => "人员、车辆",
        Targets.Ground => "人员、车辆、建筑",
        Targets.Aircraft => "空中",
        Targets.All => "全部",
        _ => mask.ToString()
    };
    static double Damage(Weapon gun, int level) => gun.Damage * R.GunPower(level);
    static double Delay(Weapon gun, int level) => gun.Delay / R.GunRate(level);
    static double Dps(Weapon gun, int level) => Damage(gun, level) / Delay(gun, level);

    void Economy()
    {
        Section("经济与人口");
        Line($"旧矿区防护阵列在开局 {R.GridStable} 秒内稳压，随后按平方曲线衰减，至第 {R.GridEnd} 秒熔断。半径至少 {R.GridRadius} 米，比最远初始占地外角至少多 {R.GridMargin} 米。");
        Line($"满功率初始设施减伤 {R.GridReduction:0%}。阵地炮位和驻军对罩内敌军火力分别增加 {R.GridGunBonus:0%} 和 {R.GridUnitBonus:0%}，临时生命最多为基础上限的 {R.GridBuffer:0%}。驻军距总部 {R.GridCore} 米外线性递减至边界。");
        Line($"每方开局 {R.StartOre} 矿。没有有效采集器时，存活的指挥基地每分钟补给 {R.EmergencyIncome} 矿。没有可用仓库时容量为 {R.ReserveCapacity}。满仓暂停采集。");
        Line($"各列按对应设施自身等级读取。起始矿按本方开局矿点位置识别。生产队列上限 {R.QueueLimit}，排队即占用人口。");
        Header("等级 起始矿/分 外矿/分 仓库容量 兵营人口 兵工厂新增兵种");
        for (int i=0; i<R.MaxLevel; i++)
            Row(i+1, R.Income[i], R.FrontIncome[i], R.Cap[i], R.Population[i],
                string.Join("、", R.Units.Where(u => u.Level == i+1).Select(u => u.Spec.Name)));
    }

    void Troops()
    {
        Section($"兵种与训练 · {R.Units.Length} 种");
        Line("常规训练在兵工厂进行。工人全失且兵工厂缺失或人口已满时，指挥基地可以同价应急训练一名工程兵。训练秒数不含排队、缺人口或出口受阻造成的等待。");
        Line("速度为基础米/秒，受地形与转向影响。载量为运输工具可用容量，占载为被运送时消耗的容量。空中单位不能作为乘员。");
        Header("兵种 键 兵工厂等级 矿石 训练秒 人口 HP 护甲 速度 视距米 载量 占载 施工量/秒");
        foreach (var u in R.Units)
            Row(u.Spec.Name, u.Spec.Key, u.Level, u.Cost, u.Seconds, u.Pop, u.Health, u.Armor, u.Spec.Speed,
                u.Sight, u.Seats, u.Spec.Air ? Empty : Cell(u.Load), u.Spec.Rate);
        Line();
        Line($"撤退速度倍率 {Cell(R.RetreatSpeed)}，空投耗时 {Cell(R.DropTime)} 秒，载具被毁时乘员存活计算系数 {Cell(R.Survival)}。视野刷新间隔配置为 {Cell(R.VisionInterval)} 秒。");
        Section("武器与目标");
        Line("下表列出所有主动武器。主副武器独立冷却，防御建筑按一级列示。DPS 为单发伤害除以标称间隔。实际结果另受弹药、视野、遮挡、飞行时间、溅射、护盾、伤害取整与模拟步长影响。");
        Header("单位或建筑 武器 类型 目标 单发 间隔秒 DPS 射程米 溅射半径米");
        void Gun(string name, string slot, Weapon g)
        {
            if (g != null)
                Row(name, slot, g.Type, Target(g.Targets), Damage(g,1), Delay(g,1), Dps(g,1), g.Range, g.Radius);
        }
        foreach (var u in R.Units)
        {
            Gun(u.Spec.Name, "主", u.Gun);
            Gun(u.Spec.Name, "副", u.Second);
        }
        foreach (Facility kind in Enum.GetValues(typeof(Facility)))
        {
            var b = R.Buildings[kind];
            Gun(b.Name, "固定", b.Gun);
        }
        Line();
        Line("伤害倍率只参与实际受击结算，能否主动选择目标由武器目标列决定。");
        Header("攻击 Personnel Light Medium Heavy Air 固定设施");
        var building = new Contact(Site(Facility.Command));
        foreach (Fire fire in Enum.GetValues(typeof(Fire)))
            if (fire != Fire.None)
                Row(new object[]{fire}.Concat(Enum.GetValues(typeof(Armor)).Cast<Armor>()
                    .Select(a => (object)R.Hit[(int)fire-1,(int)a])).Append(Engagement.Net(fire,1,building)).ToArray());
        Line();
        Line($"轰炸机载弹 {Roster.bomber.Ammo} 发，每 {Cell(R.AmmoPeriod)} 秒补一发。加速补弹消耗 {R.BoostCost} 矿，持续 {Cell(R.BoostSeconds)} 秒。");
        Line($"机动护盾容量 {R.MobileShield}，半径 {R.FieldRadius} 米。固定防空罩半径 {R.DomeRadius} 米。受击后延迟 {Cell(R.ShieldDelay)} 秒恢复，每秒恢复 {Cell(R.Recovery)}。");
    }

    void Buildings()
    {
        Section($"建筑与原址重建 · {R.Buildings.Count} 类");
        Line("三档顺序均为轻型 / 标准 / 加固。下表按平整地基、一名已到岗工程兵计算。原址重建保留已建成设施等级，按所选强度的基础造价与实际填筑量计费。指挥基地被毁即淘汰，其配置价格不能用于复活。");
        Line($"每格地基填筑额外消耗 {R.FoundationOre} 矿、{Cell(R.FoundationSeconds)} 工程兵秒。允许高差上限 {R.MaxRelief} 米，总填筑上限 {R.MaxFill} 格。多名施工人员与工程车按已到岗施工速率合计。");
        Header("设施 键 基地门槛 数量上限 占地边长格 三档矿石 施工秒 一级视距米");
        foreach (Facility kind in Enum.GetValues(typeof(Facility)))
        {
            var b = R.Buildings[kind];
            Row(b.Name, kind, b.Level, b.Limit, b.Half*2+1,
                Band(grade => (int)Math.Ceiling(b.Cost*R.Strength(grade))), b.Seconds, R.Sight(b,1));
        }
        Section("各级设施属性与升级");
        Line("升级矿石和升级秒为从前一级升到本级的增量，一级造价见上表。除指挥基地外，设施升级不能超过现有指挥基地等级。HP 为各档强度下的最大生命值。盾值只计防空罩可吸收的伤害。");
        Header("设施 等级 升级矿石 升级秒 三档最大HP 视距米 盾值 单发 间隔秒 DPS 射程米");
        foreach (Facility kind in Enum.GetValues(typeof(Facility)))
        {
            var site = Site(kind);
            var b = site.Spec;
            var g = b.Gun;
            for (int level=1; level<=R.MaxLevel; level++)
            {
                site.Level = level;
                string hp = Band(grade => { site.Grade = grade; return site.MaxHp; });
                Row(b.Name, level, level==1 ? null : (object)R.UpgradeCost(b,level-1),
                    level==1 ? null : (object)R.UpgradeTime(b,level-1), hp, R.Sight(b,level),
                    kind==Facility.Shield ? (object)R.ShieldMax(level) : null, g==null ? null : (object)Damage(g,level),
                    g==null ? null : (object)Delay(g,level), g==null ? null : (object)Dps(g,level), g?.Range);
            }
        }
    }

    void EngineeringCosts()
    {
        Section("地形工程");
        Line($"独立挖掘每格 {R.DigOre} 矿、{R.DigWork} 工量。其他工程切除已有方块每格 {R.CutOre} 矿，石材 {R.StoneWork} 工量，其余 {R.SoilWork} 工量。");
        Line("放置材料按实际操作格累计。填筑、坡道、桥梁和隧道的总价随现场方案变化。单格理论工时按一名工程兵持续施工计算，未含行军与调度。");
        Header("材料 强度 倍率 矿石/格 工量/格 HP/格 工程兵秒/格");
        foreach (Stock stock in Enum.GetValues(typeof(Stock)))
        {
            var m = R.Material(stock);
            foreach (var grade in Grades)
            {
                double factor = R.Strength(grade), work = m.work*factor;
                Row(stock, grade, factor, R.PlacedCost(m.cost,grade), work, Noise.RoundJS(m.hp*factor), work/Roster.worker.Rate);
            }
        }
    }

    public static string Generate(string rulePath)
    {
        var m = new DesignTables();
        m.Line($"# 雾谷战区 · {R.Version} 参数表");
        m.Line();
        m.Line($"由 [生成器](../../tools/unity/strategy/DesignTables.cs) 编译并读取 [对战规则](../../{rulePath}) 与同目录的模拟实现。请在项目根目录运行 ./tools/unity/strategy/tables.ps1 更新，附加 -Check 仅核对文档。");
        m.Line($"时间按模拟秒计算，每步 {Cell(Engineering.Tick)} 秒。表内小数最多显示四位。破折号表示不适用。");
        m.Economy();
        m.Troops();
        m.Buildings();
        m.EngineeringCosts();
        return m.text.ToString();
    }
}
