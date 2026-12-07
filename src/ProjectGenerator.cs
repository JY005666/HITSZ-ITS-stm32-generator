using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

internal static class ProjectGenerator
{
    private const string Token = "ITS_TEMPLATE";
    private const string AppPath = "UserCode/App";
    private static readonly string[] UserIncludePaths = { AppPath, "UserCode/Config", "UserCode/Lib" };
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Regex ProjectName = new Regex(@"\A[A-Za-z0-9_][A-Za-z0-9_-]{0,63}\z");

    internal static string TargetPath(string parent, string name)
    {
        if (!ProjectName.IsMatch(name))
            throw new ArgumentException("工程名请使用 1–64 个英文字母、数字、下划线或连字符，首字符不能是连字符。");
        if (Regex.IsMatch(name, @"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z", RegexOptions.IgnoreCase))
            throw new ArgumentException("这个工程名是 Windows 保留名称，请换一个名字。");
        return Path.Combine(NormalizeDirectory(parent), name);
    }

    internal static string NormalizeDirectory(string parent)
    {
        if (String.IsNullOrWhiteSpace(parent) || parent.Length < 3 ||
            !(parent.StartsWith(@"\\", StringComparison.Ordinal) ||
              (parent[1] == ':' && (parent[2] == '\\' || parent[2] == '/'))))
            throw new ArgumentException("请选择上一级保存文件夹，或输入完整路径。");
        return Path.GetFullPath(parent);
    }

    internal static string Create(Board board, int crystal, string name, string parent, IEnumerable<Peripheral> options)
    {
        if (!board.CrystalOptions.Contains(crystal)) throw new ArgumentException("该型号不支持这个晶振预设。");
        var routes = board.Resolve(options);
        if (routes == null) throw new ArgumentException("当前外设组合存在引脚冲突，请调整选择。");
        string target = TargetPath(parent, name);
        if (File.Exists(target) || Directory.Exists(target))
            throw new IOException("该位置已有同名文件或文件夹，请更换工程名或保存位置。");
        string outputParent = Path.GetDirectoryName(target);
        string id = Guid.NewGuid().ToString("N");
        string staging = Path.Combine(outputParent, ".its-stm32-" + id);
        Directory.CreateDirectory(staging);
        try
        {
            var code = new List<PeripheralCode>();
            foreach (var option in board.Options.Where(routes.ContainsKey))
            {
                if (option.Kind == PeripheralKind.Timer && routes.Keys.Any(next =>
                    next.Kind == PeripheralKind.Pwm && next.Instance == option.Instance)) continue;
                code.Add(new PeripheralCode(board, option, routes[option]));
            }
            Unpack(board, name, id, staging, code);
            WriteApplication(staging);
            WriteSources(board, crystal, name, staging, code);
            WriteBuildFiles(staging);
            WritePinout(board, crystal, name, staging, routes);
            Directory.Move(staging, target);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        return Path.Combine(target, name + ".code-workspace");
    }

    private static void Unpack(Board board, string name, string id, string staging, List<PeripheralCode> modules)
    {
        var drivers = new HashSet<string>(modules.Select(code => code.Driver));
        if (drivers.Contains("tim")) drivers.Add("tim_ex");
        string basePrefix = board.Template.Id + "/base/";
        string driverPrefix = board.Template.Id + "/drivers/";
        using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("firmware.zip"))
        using (var archive = new ZipArchive(resource, ZipArchiveMode.Read))
        {
            foreach (var entry in archive.Entries)
            {
                string path;
                if (entry.FullName.StartsWith(basePrefix, StringComparison.Ordinal))
                    path = entry.FullName.Substring(basePrefix.Length);
                else if (entry.FullName.StartsWith(driverPrefix, StringComparison.Ordinal))
                {
                    path = entry.FullName.Substring(driverPrefix.Length);
                    if (!drivers.Any(driver => path.EndsWith("_hal_" + driver + ".c", StringComparison.Ordinal))) continue;
                }
                else continue;
                if (path == "") continue;
                string destination = Path.GetFullPath(Path.Combine(staging, path.Replace(Token, name)));
                if (!destination.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("工程模板包含无效路径。");
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                using (Stream input = entry.Open())
                {
                    if (path == "Makefile" || path == ".eide/eide.yml" || path == ".vscode/launch.json" ||
                        path.EndsWith(".ioc", StringComparison.Ordinal))
                    {
                        using (var reader = new StreamReader(input, Utf8))
                            System.IO.File.WriteAllText(destination, reader.ReadToEnd().Replace("__UID__", id).Replace(Token, name), Utf8);
                    }
                    else
                    {
                        using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write)) input.CopyTo(output);
                    }
                }
            }
        }
    }

    private static void WriteApplication(string staging)
    {
        foreach (string path in UserIncludePaths)
            Directory.CreateDirectory(Path.Combine(staging, path));

        string app = Path.Combine(staging, AppPath);
        File.WriteAllText(Path.Combine(app, "app.c"), "#include \"app.h\"\n\nvoid App_Init(void)\n{\n" +
            "  /* 在此添加应用初始化代码。 */\n}\n", Utf8);
        File.WriteAllText(Path.Combine(app, "app.h"), "#ifndef ITS_APP_H\n#define ITS_APP_H\n\n" +
            "#ifdef __cplusplus\nextern \"C\" {\n#endif\n\nvoid App_Init(void);\n\n" +
            "#ifdef __cplusplus\n}\n#endif\n\n#endif\n", Utf8);
    }

    private static void WriteSources(Board board, int crystal, string name, string staging, List<PeripheralCode> modules)
    {
        string core = Path.Combine(staging, "Core", "Src");
        string family = "stm32" + board.Family + "xx";
        string mainPath = Path.Combine(core, "main.c");
        string main = File.ReadAllText(mainPath, Utf8);
        string configPath = Path.Combine(staging, "Core", "Inc", family + "_hal_conf.h");
        string config = File.ReadAllText(configPath, Utf8);
        if (board.IsF4)
        {
            main = main.Replace("PLLM = 25", "PLLM = " + crystal);
            string hertz = (crystal * 1000000).ToString();
            config = Regex.Replace(config, @"(#[ \t]*define[ \t]+HSE_VALUE[ \t]+)25000000",
                match => match.Groups[1].Value + hertz);
            string systemPath = Path.Combine(core, "system_stm32f4xx.c");
            string system = File.ReadAllText(systemPath, Utf8).Replace("((uint32_t)25000000) /*!< Default value", "((uint32_t)" + hertz + ") /*!< Default value");
            File.WriteAllText(systemPath, system, Utf8);
        }
        if (board != board.Template)
        {
            // Make and EIDE already reference the same linker script in the F407 template.
            string linkerPath = Path.Combine(staging, "STM32F407XX_FLASH.ld");
            string templateFlash = board.Template.FlashKiB + "K";
            string flash = board.FlashKiB + "K";
            string linker = File.ReadAllText(linkerPath, Utf8)
                .Replace(board.Template.CubeMxId, board.CubeMxId)
                .Replace(templateFlash + "bytes FLASH", flash + "bytes FLASH")
                .Replace("LENGTH = " + templateFlash, "LENGTH = " + flash);
            File.WriteAllText(linkerPath, linker, Utf8);
        }
        foreach (var group in modules.GroupBy(module => module.File))
        {
            string stem = group.Key;
            string guard = "__" + stem.ToUpperInvariant() + "_H__";
            var header = new StringBuilder("#ifndef " + guard + "\n#define " + guard + "\n\n#include \"main.h\"\n\n");
            header.AppendLine("#ifdef __cplusplus\nextern \"C\" {\n#endif\n");
            var source = new StringBuilder("#include \"" + stem + ".h\"\n\n/* USER CODE BEGIN 0 */\n/* USER CODE END 0 */\n\n");
            foreach (var module in group)
            {
                header.AppendFormat("extern {0}\nvoid {1}(void);\n", module.Declaration, module.Function);
                source.AppendLine(module.Declaration);
            }
            source.AppendLine();
            foreach (var module in group) source.AppendLine(module.CSource());
            source.AppendLine("/* USER CODE BEGIN 1 */\n/* USER CODE END 1 */");
            header.AppendLine("\n#ifdef __cplusplus\n}\n#endif\n#endif");
            File.WriteAllText(Path.Combine(staging, "Core", "Inc", stem + ".h"), header.ToString(), Utf8);
            File.WriteAllText(Path.Combine(core, stem + ".c"), source.ToString(), Utf8);
            main = main.Replace("/* Private includes", "#include \"" + stem + ".h\"\n\n/* Private includes");
        }
        string calls = String.Concat(modules.Select(module => "  " + module.Function + "();\n"));
        main = main.Replace("/* USER CODE BEGIN Includes */", "/* USER CODE BEGIN Includes */\n#include \"app.h\"");
        main = main.Replace("  /* USER CODE BEGIN 2 */", calls + "  /* USER CODE BEGIN 2 */\n  App_Init();");
        File.WriteAllText(mainPath, main, Utf8);
        if (modules.Any(module => module.IsF407Can1)) WriteCan1Interrupt(staging);
        foreach (string driver in modules.Select(module => module.Driver).Distinct())
        {
            string setting = "#define HAL_" + driver.ToUpperInvariant() + "_MODULE_ENABLED";
            config = config.Replace("/* " + setting + " */", setting);
        }
        File.WriteAllText(configPath, config, Utf8);

        WriteIoc(board, crystal, Path.Combine(staging, name + ".ioc"), modules);
    }

    private static void WriteBuildFiles(string staging)
    {
        string makefilePath = Path.Combine(staging, "Makefile");
        string makefile = File.ReadAllText(makefilePath, Utf8);
        var sources = Directory.GetFiles(staging, "*.c", SearchOption.AllDirectories)
            .Select(path => path.Substring(staging.Length + 1).Replace('\\', '/')).OrderBy(path => path, StringComparer.Ordinal);
        makefile = Regex.Replace(makefile, @"(?s)C_SOURCES =.*?(?=# ASM sources)",
            _ => "C_SOURCES = \\\n" + String.Join(" \\\n", sources) + "\n\n");
        string includeFlags = String.Join(" \\\n", UserIncludePaths.Select(path => "-I" + path));
        makefile = Regex.Replace(makefile, @"(?s)C_INCLUDES =.*?(?=# compile gcc flags)",
            match => match.Value.TrimEnd() + " \\\n" + includeFlags + "\n\n");
        File.WriteAllText(makefilePath, makefile, Utf8);

        string eidePath = Path.Combine(staging, ".eide", "eide.yml");
        string eide = File.ReadAllText(eidePath, Utf8);
        eide = Regex.Replace(eide, @"(?m)^  - Drivers\r?$", "  - Drivers\n  - UserCode");
        eide = eide.Replace("      incList: []", "      incList:\n" +
            String.Join("\n", UserIncludePaths.Select(path => "        - " + path)));
        File.WriteAllText(eidePath, eide, Utf8);

        // CubeMX uses these paths when regenerating the project's Makefile.
        File.WriteAllText(Path.Combine(staging, ".extSettings"), "[ProjectFiles]\nHeaderPath=" +
            String.Join(";", UserIncludePaths) + "\n\n[Groups]\nUserCode=" + AppPath + "/app.c;" + AppPath + "/app.h\n", Utf8);
    }

    private static void WriteCan1Interrupt(string staging)
    {
        string sourcePath = Path.Combine(staging, "Core", "Src", "stm32f4xx_it.c");
        string source = File.ReadAllText(sourcePath, Utf8)
            .Replace("#include \"stm32f4xx_it.h\"", "#include \"stm32f4xx_it.h\"\n#include \"can.h\"")
            .Replace("/* USER CODE BEGIN 1 */", "void CAN1_RX0_IRQHandler(void)\n{\n" +
                "  /* USER CODE BEGIN CAN1_RX0_IRQn 0 */\n  /* USER CODE END CAN1_RX0_IRQn 0 */\n" +
                "  HAL_CAN_IRQHandler(&hcan1);\n" +
                "  /* USER CODE BEGIN CAN1_RX0_IRQn 1 */\n  /* USER CODE END CAN1_RX0_IRQn 1 */\n}" +
                "\n\n/* USER CODE BEGIN 1 */");
        File.WriteAllText(sourcePath, source, Utf8);

        string headerPath = Path.Combine(staging, "Core", "Inc", "stm32f4xx_it.h");
        string header = File.ReadAllText(headerPath, Utf8)
            .Replace("/* USER CODE BEGIN EFP */", "void CAN1_RX0_IRQHandler(void);\n/* USER CODE BEGIN EFP */");
        File.WriteAllText(headerPath, header, Utf8);
    }

    private static void WriteIoc(Board board, int crystal, string path, List<PeripheralCode> modules)
    {
        var settings = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in File.ReadLines(path, Utf8).Where(line => !line.StartsWith("#", StringComparison.Ordinal)))
        {
            int split = line.IndexOf('=');
            if (split < 0) continue;
            string key = line.Substring(0, split);
            if (!Regex.IsMatch(key, @"\AMcu\.(IP|Pin)\d+\z")) settings[key] = line.Substring(split + 1);
        }
        settings["Mcu.CPN"] = board.Id;
        settings["Mcu.UserName"] = board.CubeMxId;
        settings["ProjectManager.DeviceId"] = board.CubeMxId;
        if (board.IsF4)
        {
            settings["RCC.HSE_VALUE"] = (crystal * 1000000).ToString();
            settings["RCC.PLLM"] = crystal.ToString();
            settings["RCC.RTCHSEDivFreq_Value"] = (crystal * 500000).ToString();
        }
        var pins = new List<string>(board.ReservedPins) { "VP_SYS_VS_Systick" };
        foreach (var module in modules) module.AddIoc(settings, pins);
        var ips = modules.Select(module => module.Option.Instance).Concat(new[] { "NVIC", "RCC", "SYS" })
            .OrderBy(ip => ip, StringComparer.Ordinal).ToArray();
        for (int index = 0; index < ips.Length; index++) settings["Mcu.IP" + index] = ips[index];
        for (int index = 0; index < pins.Count; index++) settings["Mcu.Pin" + index] = pins[index];
        settings["Mcu.IPNb"] = ips.Length.ToString();
        settings["Mcu.PinsNb"] = pins.Count.ToString();
        settings["ProjectManager.functionlistsort"] = "1-SystemClock_Config-RCC-false-HAL-false,2-MX_GPIO_Init-GPIO-false-HAL-true" +
            String.Concat(modules.Select((module, index) =>
                "," + (index + 3) + "-" + module.Function + "-" + module.Option.Instance + "-false-HAL-true"));
        File.WriteAllText(path, "#MicroXplorer Configuration settings - do not modify\n" +
            String.Concat(settings.Select(setting => setting.Key + "=" + setting.Value + "\n")), Utf8);
    }

    private static void WritePinout(Board board, int crystal, string name, string staging, Dictionary<Peripheral, PinRoute> routes)
    {
        var text = new StringBuilder("# " + name + " 引脚配置\n\n");
        text.AppendFormat("芯片为 {0}，外部晶振为 {1} MHz，系统主频为 {2} MHz。\n\n", board.Id, crystal, board.SystemClock);
        text.AppendLine("SWD 使用 PA13 / PA14。引脚顺序为串口 TX / RX、CAN RX / TX、I²C SCL / SDA、SPI SCK / MISO / MOSI。");
        text.AppendLine("\n| 外设 | 分配结果 |\n| --- | --- |");
        foreach (var option in board.Options.Where(routes.ContainsKey))
            text.AppendFormat("| {0} | {1} |\n", option.Label, routes[option].Display);
        if (routes.Count == 0) text.AppendLine("| 用户外设 | 未启用 |");
        File.WriteAllText(Path.Combine(staging, "PINOUT.md"), text.ToString(), Utf8);
    }
}
