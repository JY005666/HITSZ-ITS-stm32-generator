using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class GeneratorSession
{
    internal static readonly string[] Categories = { "串口", "定时器", "PWM 输出", "CAN 总线", "I²C 总线", "SPI 总线" };
    internal static readonly string[] Identifiers = { "USART / UART", "TIM", "TIM / PWM", "CAN", "I²C", "SPI" };
    internal static readonly string[] Defaults = {
        "异步串口  ·  115200 baud  ·  8-N-1",
        "内部时钟  ·  单独启用时为 1 ms",
        "舵机  ·  50 Hz  ·  中位脉宽 1.5 ms",
        "C610 / C620  ·  1 Mbit/s  ·  正常模式",
        "100 kHz  ·  7 位地址",
        "主机  ·  Mode 0  ·  8 位  ·  SCK ≤ 1 MHz"
    };
    internal static readonly Board[] Boards = { Board.F103, Board.F407, Board.F407VG };
    internal static readonly int[] Frequencies = Boards.SelectMany(board => board.CrystalOptions).Distinct().OrderBy(mhz => mhz).ToArray();

    private readonly Dictionary<Board, HashSet<Peripheral>> choices =
        Boards.ToDictionary(board => board, board => new HashSet<Peripheral>());
    private readonly Dictionary<Board, int> crystals = Boards.ToDictionary(board => board, board => board.CrystalOptions.Last());

    internal Board Model = Board.F103;
    internal PeripheralKind Category = PeripheralKind.Serial;
    internal int Crystal { get { return crystals[Model]; } set { crystals[Model] = value; } }
    internal HashSet<Peripheral> Selected { get { return choices[Model]; } }
    internal IEnumerable<Peripheral> CurrentGroup { get { return Model.Options.Where(option => option.Kind == Category); } }
    internal string SelectionSummary { get { return Selected.Count == 0 ? "基础工程" : "共选中 " + Selected.Count + " 项外设"; } }
    internal string SelectionHint { get { return Selected.Count == 0 ? "可直接生成，或勾选需要初始化的外设。" :
        "引脚以卡片和生成的 PINOUT.md 为准。"; } }

    internal string Toggle(Peripheral option, bool enabled)
    {
        if (!enabled)
        {
            Selected.Remove(option);
            return "";
        }
        if (Model.Resolve(Selected.Concat(new[] { option })) != null)
        {
            Selected.Add(option);
            return "";
        }
        var blockers = Selected.Where(selected =>
            Model.Resolve(Selected.Where(item => item != selected).Concat(new[] { option })) != null)
            .Select(selected => selected.Label).ToArray();
        string reason = blockers.Length == 0 ? "当前组合没有可用的引脚分配。" :
            "可取消 " + String.Join("、", blockers) + " 中的一项再试。";
        return option.Label + " 存在引脚冲突。 " + reason;
    }

    internal string ToggleGroup()
    {
        var options = CurrentGroup.ToArray();
        if (!options.All(Selected.Contains)) return SelectMany(options);
        Selected.ExceptWith(options);
        return "";
    }

    internal string SelectMany(IEnumerable<Peripheral> options)
    {
        var skipped = new List<string>();
        foreach (var option in options.Where(option => !Selected.Contains(option)))
        {
            if (Model.Resolve(Selected.Concat(new[] { option })) == null) skipped.Add(option.Label);
            else Selected.Add(option);
        }
        return skipped.Count == 0 ? "" : "引脚冲突，跳过 " + String.Join("、", skipped) + "。";
    }
}
