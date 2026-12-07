using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

internal sealed class PeripheralCode
{
    private const int TimerPeriodTicks = 1000;
    private const int ServoPeriodTicks = 20000;
    private const int ServoCenterTicks = 1500;
    private const string CanNormalMode = "CAN_MODE_NORMAL";
    private const string CanSyncJumpWidth = "CAN_SJW_1TQ";
    private const string Can1GpioSpeed = "GPIO_SPEED_FREQ_VERY_HIGH";
    private const int Can1ReceivePriority = 5;
    internal readonly Peripheral Option;
    internal readonly PinRoute Route;
    internal readonly string File;
    internal readonly string Driver;
    internal readonly string HandleType;
    internal readonly string Handle;
    internal readonly string Function;
    internal readonly string[] Signals;
    internal readonly string PinMode;
    private readonly Board board;

    internal PeripheralCode(Board board, Peripheral option, PinRoute route)
    {
        this.board = board;
        Option = option;
        Route = route;
        string ip = option.Instance;
        string suffix = ip.Substring(ip.Length - 1);
        switch (option.Kind)
        {
            case PeripheralKind.Serial:
                File = "usart"; Driver = "uart"; HandleType = "UART"; Handle = "huart" + suffix;
                Function = "MX_" + ip + (ip.StartsWith("USART") ? "_UART_Init" : "_Init");
                Signals = new[] { ip + "_TX", ip + "_RX" }; PinMode = "Asynchronous"; break;
            case PeripheralKind.Timer:
            case PeripheralKind.Pwm:
                File = Driver = "tim"; HandleType = "TIM"; Handle = "htim" + ip.Substring(3);
                Function = "MX_" + ip + "_Init"; Signals = new[] { ip + "_CH" + route.Channel }; PinMode = ""; break;
            case PeripheralKind.Can:
                File = Driver = "can"; HandleType = "CAN"; Handle = ip == "CAN" ? "hcan" : "hcan" + suffix;
                Function = "MX_" + ip + "_Init"; Signals = new[] { ip + "_RX", ip + "_TX" }; PinMode = "CAN_Activate"; break;
            case PeripheralKind.I2c:
                File = Driver = "i2c"; HandleType = "I2C"; Handle = "hi2c" + suffix;
                Function = "MX_" + ip + "_Init"; Signals = new[] { ip + "_SCL", ip + "_SDA" }; PinMode = "I2C"; break;
            case PeripheralKind.Spi:
                File = Driver = "spi"; HandleType = "SPI"; Handle = "hspi" + suffix;
                Function = "MX_" + ip + "_Init"; Signals = new[] { ip + "_SCK", ip + "_MISO", ip + "_MOSI" }; PinMode = "Full_Duplex_Master"; break;
            default: throw new ArgumentOutOfRangeException();
        }
    }

    internal string Declaration { get { return HandleType + "_HandleTypeDef " + Handle + ";"; } }
    internal bool IsF407Can1 { get { return board.IsF4 && Option.Instance == "CAN1"; } }

    // Use a 1 MHz timer counter for both time bases, so one count is one microsecond.
    private string TimerPrescaler { get { return (board.TimerClock(Option.Instance) - 1).ToString(); } }
    private string TimerPeriod { get { return ((Option.Kind == PeripheralKind.Pwm ? ServoPeriodTicks : TimerPeriodTicks) - 1).ToString(); } }
    // APB1 is 36 MHz on F103 and 42 MHz on F407 with either HSE option.
    // Gantry_Trial uses 42 / (6 * 7) for CAN1. CAN2 uses 42 / (3 * 14),
    // and the F103 uses 36 / (2 * 18). Each gives 1 Mbit/s.
    private string CanPrescaler { get { return IsF407Can1 ? "6" : board.IsF4 ? "3" : "2"; } }
    private string CanSegment1 { get { return IsF407Can1 ? "CAN_BS1_5TQ" : board.IsF4 ? "CAN_BS1_11TQ" : "CAN_BS1_14TQ"; } }
    private string CanSegment2 { get { return IsF407Can1 ? "CAN_BS2_1TQ" : board.IsF4 ? "CAN_BS2_2TQ" : "CAN_BS2_3TQ"; } }
    // SPI1 is on APB2. The resulting SCK is below 1 MHz on both boards.
    private string SpiPrescaler { get { return Option.Instance == "SPI1" ? "SPI_BAUDRATEPRESCALER_128" : "SPI_BAUDRATEPRESCALER_64"; } }

    internal void AddIoc(IDictionary<string, string> settings, IList<string> pins)
    {
        string ip = Option.Instance;
        var options = new SortedDictionary<string, string>();
        switch (Option.Kind)
        {
            case PeripheralKind.Serial:
                options["BaudRate"] = "115200"; options["VirtualMode"] = "VM_ASYNC"; break;
            case PeripheralKind.Timer:
            case PeripheralKind.Pwm:
                string clock = "VP_" + ip + "_VS_ClockSourceINT";
                pins.Add(clock);
                settings[clock + ".Mode"] = new[] { "TIM6", "TIM7", "TIM10", "TIM11", "TIM13", "TIM14" }.Contains(ip) ?
                    "Enable_Timer" : "Internal";
                settings[clock + ".Signal"] = ip + "_VS_ClockSourceINT";
                options["Prescaler"] = TimerPrescaler;
                options["Period"] = TimerPeriod;
                if (Option.Kind == PeripheralKind.Pwm)
                {
                    string channel = "PWM Generation" + Route.Channel + " CH" + Route.Channel;
                    options["Channel-" + channel] = "TIM_CHANNEL_" + Route.Channel;
                    options["Pulse-" + channel] = ServoCenterTicks.ToString();
                    string signal = ip == "TIM2" && Route.Channel == 1 ? "TIM2_CH1_ETR" : Signals[0];
                    settings[Route.Pins[0] + ".Signal"] = "S_" + signal;
                    settings["SH.S_" + signal + ".0"] = Signals[0] + "," + channel;
                    settings["SH.S_" + signal + ".ConfNb"] = "1";
                    pins.Add(Route.Pins[0]);
                }
                break;
            case PeripheralKind.Can:
                options["Prescaler"] = CanPrescaler;
                options["BS1"] = CanSegment1;
                options["BS2"] = CanSegment2;
                if (IsF407Can1)
                {
                    options["Mode"] = CanNormalMode;
                    options["SJW"] = CanSyncJumpWidth;
                    settings["NVIC.CAN1_RX0_IRQn"] = @"true\:" + Can1ReceivePriority + @"\:0\:false\:false\:true\:true\:true\:true\:true";
                }
                break;
            case PeripheralKind.I2c:
                options["ClockSpeed"] = "100000"; break;
            case PeripheralKind.Spi:
                options["VirtualType"] = "VM_MASTER"; options["Mode"] = "SPI_MODE_MASTER";
                options["Direction"] = "SPI_DIRECTION_2LINES"; options["BaudRatePrescaler"] = SpiPrescaler;
                break;
        }
        if (PinMode != "")
        {
            for (int index = 0; index < Route.Pins.Length; index++)
            {
                string pin = Route.Pins[index];
                pins.Add(pin);
                settings[pin + ".Signal"] = Signals[index];
                settings[pin + ".Mode"] = PinMode;
                if (IsF407Can1)
                {
                    settings[pin + ".GPIOParameters"] = "GPIO_Speed";
                    settings[pin + ".GPIO_Speed"] = Can1GpioSpeed;
                }
            }
        }
        foreach (var setting in options)
            settings[ip + "." + setting.Key.Replace(" ", "\\ ")] = setting.Value;
        settings[ip + ".IPParameters"] = String.Join(",", options.Keys);
    }

    internal string CSource()
    {
        var code = new StringBuilder();
        string instance = Option.ClockInstance;
        code.AppendFormat("void {0}(void)\n{{\n", Function);
        code.AppendFormat("  /* USER CODE BEGIN {0}_Init 0 */\n  /* USER CODE END {0}_Init 0 */\n", Option.Instance);
        if (Route.Pins.Length > 0) code.AppendLine("  GPIO_InitTypeDef gpio = {0};");
        if (Option.Kind == PeripheralKind.Pwm) code.AppendLine("  TIM_OC_InitTypeDef channel = {0};");
        if (instance == "CAN2") code.AppendLine("  __HAL_RCC_CAN1_CLK_ENABLE();");
        code.AppendFormat("  __HAL_RCC_{0}_CLK_ENABLE();\n", instance);
        foreach (char port in Route.Pins.Select(pin => pin[1]).Distinct())
            code.AppendFormat("  __HAL_RCC_GPIO{0}_CLK_ENABLE();\n", port);
        if (Route.Remap != "") code.AppendFormat("  __HAL_AFIO_REMAP_{0}();\n", Route.Remap);
        for (int index = 0; index < Route.Pins.Length; index++)
            AddGpio(code, Route.Pins[index], index);
        code.AppendFormat("  {0}.Instance = {1};\n", Handle, instance);
        string[] fields = InitFields();
        for (int field = 0; field < fields.Length; field += 2)
            code.AppendFormat("  {0}.Init.{1} = {2};\n", Handle, fields[field], fields[field + 1]);

        string driverFunction = HandleType;
        if (Option.Kind == PeripheralKind.Timer) driverFunction = "TIM_Base";
        if (Option.Kind == PeripheralKind.Pwm) driverFunction = "TIM_PWM";
        code.AppendFormat("  if (HAL_{0}_Init(&{1}) != HAL_OK)\n    Error_Handler();\n", driverFunction, Handle);
        if (IsF407Can1)
        {
            code.AppendFormat("  HAL_NVIC_SetPriority(CAN1_RX0_IRQn, {0}, 0);\n", Can1ReceivePriority);
            code.AppendLine("  HAL_NVIC_EnableIRQ(CAN1_RX0_IRQn);");
        }
        if (Option.Kind == PeripheralKind.Pwm)
        {
            code.AppendLine("  channel.OCMode = TIM_OCMODE_PWM1;");
            code.AppendFormat("  channel.Pulse = {0};\n", ServoCenterTicks);
            code.AppendLine("  channel.OCPolarity = TIM_OCPOLARITY_HIGH;");
            code.AppendLine("  channel.OCFastMode = TIM_OCFAST_DISABLE;");
            code.AppendFormat("  if (HAL_TIM_PWM_ConfigChannel(&{0}, &channel, TIM_CHANNEL_{1}) != HAL_OK)\n    Error_Handler();\n", Handle, Route.Channel);
        }
        code.AppendFormat("  /* USER CODE BEGIN {0}_Init 2 */\n  /* USER CODE END {0}_Init 2 */\n}}\n", Option.Instance);
        return code.ToString();
    }

    private void AddGpio(StringBuilder code, string pin, int index)
    {
        string mode = "GPIO_MODE_AF_PP";
        if (Option.Kind == PeripheralKind.I2c) mode = "GPIO_MODE_AF_OD";
        if (!board.IsF4 &&
            ((Option.Kind == PeripheralKind.Serial && index == 1) ||
             (Option.Kind == PeripheralKind.Can && index == 0) ||
             (Option.Kind == PeripheralKind.Spi && index == 1))) mode = "GPIO_MODE_INPUT";
        code.AppendFormat("  gpio.Pin = GPIO_PIN_{0};\n", pin.Split('-')[0].Substring(2));
        code.AppendFormat("  gpio.Mode = {0};\n", mode);
        code.AppendLine("  gpio.Pull = GPIO_NOPULL;");
        code.AppendFormat("  gpio.Speed = {0};\n", IsF407Can1 ? Can1GpioSpeed : "GPIO_SPEED_FREQ_HIGH");
        if (board.IsF4) code.AppendFormat("  gpio.Alternate = {0};\n", Option.Alternate);
        code.AppendFormat("  HAL_GPIO_Init(GPIO{0}, &gpio);\n", pin[1]);
    }

    private string[] InitFields()
    {
        switch (Option.Kind)
        {
            case PeripheralKind.Serial:
                return new[] { "BaudRate", "115200", "WordLength", "UART_WORDLENGTH_8B", "StopBits", "UART_STOPBITS_1",
                    "Parity", "UART_PARITY_NONE", "Mode", "UART_MODE_TX_RX", "HwFlowCtl", "UART_HWCONTROL_NONE" };
            case PeripheralKind.Timer:
            case PeripheralKind.Pwm:
                return new[] { "Prescaler", TimerPrescaler,
                    "CounterMode", "TIM_COUNTERMODE_UP", "Period", TimerPeriod, "ClockDivision", "TIM_CLOCKDIVISION_DIV1",
                    "AutoReloadPreload", "TIM_AUTORELOAD_PRELOAD_DISABLE" };
            case PeripheralKind.Can:
                return new[] { "Prescaler", CanPrescaler, "Mode", CanNormalMode,
                    "SyncJumpWidth", CanSyncJumpWidth, "TimeSeg1", CanSegment1, "TimeSeg2", CanSegment2,
                    "TimeTriggeredMode", "DISABLE", "AutoBusOff", "DISABLE", "AutoWakeUp", "DISABLE",
                    "AutoRetransmission", "DISABLE", "ReceiveFifoLocked", "DISABLE", "TransmitFifoPriority", "DISABLE" };
            case PeripheralKind.I2c:
                return new[] { "ClockSpeed", "100000", "DutyCycle", "I2C_DUTYCYCLE_2", "OwnAddress1", "0",
                    "AddressingMode", "I2C_ADDRESSINGMODE_7BIT", "DualAddressMode", "I2C_DUALADDRESS_DISABLE",
                    "OwnAddress2", "0", "GeneralCallMode", "I2C_GENERALCALL_DISABLE", "NoStretchMode", "I2C_NOSTRETCH_DISABLE" };
            case PeripheralKind.Spi:
                return new[] { "Mode", "SPI_MODE_MASTER", "Direction", "SPI_DIRECTION_2LINES", "DataSize", "SPI_DATASIZE_8BIT",
                    "CLKPolarity", "SPI_POLARITY_LOW", "CLKPhase", "SPI_PHASE_1EDGE", "NSS", "SPI_NSS_SOFT",
                    "BaudRatePrescaler", SpiPrescaler, "FirstBit", "SPI_FIRSTBIT_MSB", "TIMode", "SPI_TIMODE_DISABLE",
                    "CRCCalculation", "SPI_CRCCALCULATION_DISABLE", "CRCPolynomial", "7" };
            default: throw new ArgumentOutOfRangeException();
        }
    }
}
