using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("WakeMeUp for Windows")]
[assembly: AssemblyProduct("WakeMeUp for Windows")]
[assembly: AssemblyDescription("Wake-on-LAN utility for Windows")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        bool first;
        using (var instance = new System.Threading.Mutex(true, "Local\\WakeOnLanModern", out first))
        {
            if (!first)
                return;
            var app = new Application();
            app.Run(CreateWindow());
        }
    }

    internal static Window CreateWindow()
    {
        return CreateWindow(new DeviceStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WakeOnLanModern", "devices.xml")));
    }

    internal static Window CreateWindow(DeviceStore store)
    {
        Window window;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
            window = (Window)XamlReader.Load(stream);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("App.ico"))
            window.Icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        var mac = (TextBox)window.FindName("Mac");
        var address = (TextBox)window.FindName("Address");
        var addressLabel = (Label)window.FindName("AddressLabel");
        var mask = (TextBox)window.FindName("Mask");
        var port = (TextBox)window.FindName("Port");
        var local = (RadioButton)window.FindName("Local");
        var remote = (RadioButton)window.FindName("Remote");
        var status = (TextBlock)window.FindName("Status");
        var form = (Border)window.FindName("Form");
        var language = (ComboBox)window.FindName("Language");
        var library = (StackPanel)window.FindName("Library");
        var devices = (StackPanel)window.FindName("Devices");
        var empty = (TextBlock)window.FindName("Empty");
        var count = (TextBlock)window.FindName("DevicesLabel");
        var add = (Button)window.FindName("AddDevice");
        var name = (TextBox)window.FindName("DeviceName");
        var save = (Button)window.FindName("SaveDevice");
        var cancel = (Button)window.FindName("CancelEdit");
        var records = new List<Device>();
        bool storageReady = true;
        try { records = store.Load(); }
        catch (Exception error)
        {
            if (!IsStorageError(error)) throw;
            storageReady = false;
        }

        bool chinese = false;
        Device editing = null;
        Func<string, string, string> tr = (en, zh) => chinese ? zh : en;
        Action<string, string, Brush> show = (en, zh, color) =>
        {
            status.Text = tr(en, zh);
            status.Foreground = color;
        };
        Action updateAddress = () => addressLabel.Content = local.IsChecked == true
            ? tr("Local IPv4 address", "局域网 IPv4 地址")
            : tr("Hostname or IPv4 address", "域名或 IPv4 地址");
        local.Checked += delegate
        {
            if (String.IsNullOrWhiteSpace(address.Text)) address.Text = "255.255.255.255";
            updateAddress();
        };
        remote.Checked += delegate
        {
            if (address.Text == "255.255.255.255") address.Clear();
            updateAddress();
        };

        Action<Device> edit = device =>
        {
            if (device == null && records.Count >= DeviceStore.Limit)
            {
                show("All 10 slots are full. Delete a computer first.", "已保存 10 台电脑。请先删除一条记录。", Brushes.Firebrick);
                return;
            }
            editing = device;
            name.Text = device == null ? "" : device.Name;
            mac.Text = device == null ? "" : device.Mac;
            if (device == null || device.Local) local.IsChecked = true;
            else remote.IsChecked = true;
            address.Text = device == null ? "255.255.255.255" : device.Address;
            mask.Text = device == null ? "255.255.255.255" : device.Mask;
            port.Text = device == null ? "9" : device.Port;
            library.Visibility = Visibility.Collapsed;
            form.Visibility = Visibility.Visible;
            status.Text = "";
            name.Focus();
        };

        Func<List<Device>, bool> commit = next =>
        {
            try { store.Save(next); }
            catch (Exception error)
            {
                if (!IsStorageError(error)) throw;
                show("Could not save changes.", "无法保存更改。", Brushes.Firebrick);
                return false;
            }
            records = next;
            return true;
        };

        Action render = null;
        render = () =>
        {
            count.Text = tr("Saved computers", "已保存的电脑") + "  " + records.Count + "/" + DeviceStore.Limit;
            empty.Text = tr("No computers saved yet.", "还没有保存电脑。");
            empty.Visibility = records.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            devices.Children.Clear();
            foreach (var record in records)
            {
                var device = record;
                var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(actions, Dock.Right);
                row.Children.Add(actions);
                var wake = RowButton(actions, tr("Wake", "唤醒"), device.Name);
                wake.Background = new SolidColorBrush(Color.FromRgb(36, 90, 219));
                wake.Foreground = Brushes.White;
                var change = RowButton(actions, tr("Edit", "编辑"), device.Name);
                var delete = RowButton(actions, tr("Delete", "删除"), device.Name);
                var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                details.Children.Add(new TextBlock { Text = device.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = device.Name });
                details.Children.Add(new TextBlock { Text = device.Address + ":" + device.Port, Foreground = Brushes.DimGray, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(details);
                devices.Children.Add(row);
                change.Click += delegate { edit(device); };
                delete.Click += delegate
                {
                    if (MessageBox.Show(window, tr("Delete “" + device.Name + "”?", "删除“" + device.Name + "”？"),
                        tr("Delete computer", "删除电脑"), MessageBoxButton.YesNo, MessageBoxImage.Question,
                        MessageBoxResult.No) != MessageBoxResult.Yes)
                        return;
                    var next = new List<Device>(records);
                    next.Remove(device);
                    if (commit(next))
                    {
                        render();
                        show("Computer deleted.", "电脑已删除。", Brushes.DarkGreen);
                    }
                };
                wake.Click += async delegate
                {
                    library.IsEnabled = false;
                    language.IsEnabled = false;
                    show("Sending to " + device.Name + "…", "正在向 " + device.Name + " 发送…", Brushes.DimGray);
                    try
                    {
                        var target = await SendAsync(device.Mac, device.Address, device.Mask, device.Port, device.Local, chinese);
                        show("Packet sent for " + device.Name + " (" + target + ").", "已为 " + device.Name + " 发送唤醒包（" + target + "）。", Brushes.DarkGreen);
                    }
                    catch (ArgumentException error)
                    {
                        show(device.Name + ": " + error.Message, device.Name + "：" + error.Message, Brushes.Firebrick);
                    }
                    catch (SocketException error)
                    {
                        show("Could not send for " + device.Name + " (" + error.SocketErrorCode + ").",
                            device.Name + " 发送失败（" + error.SocketErrorCode + "）。", Brushes.Firebrick);
                    }
                    finally
                    {
                        library.IsEnabled = true;
                        language.IsEnabled = true;
                    }
                };
            }
        };

        Action closeEditor = () =>
        {
            editing = null;
            form.Visibility = Visibility.Collapsed;
            library.Visibility = Visibility.Visible;
            status.Text = "";
            add.Focus();
        };
        add.IsEnabled = storageReady;
        add.Click += delegate { edit(null); };
        cancel.Click += delegate { closeEditor(); };
        save.Click += delegate
        {
            var key = name.Text.Trim();
            if (key.Length == 0)
            {
                show("Enter a computer name.", "请输入电脑名称。", Brushes.Firebrick);
                name.Focus();
                return;
            }
            if (records.Any(item => item != editing && String.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase)))
            {
                show("This computer name is already in use.", "该电脑名称已被使用。", Brushes.Firebrick);
                return;
            }
            var device = new Device { Name = key, Mac = mac.Text.Trim(), Address = address.Text.Trim(),
                Mask = mask.Text.Trim(), Port = port.Text.Trim(), Local = local.IsChecked == true };
            try { Validate(device.Mac, device.Address, device.Mask, device.Port, device.Local, chinese); }
            catch (ArgumentException error)
            {
                show(error.Message, error.Message, Brushes.Firebrick);
                return;
            }
            var next = new List<Device>(records);
            if (editing == null) next.Add(device);
            else next[next.IndexOf(editing)] = device;
            if (commit(next))
            {
                closeEditor();
                render();
                show("Computer saved.", "电脑已保存。", Brushes.DarkGreen);
            }
        };

        language.SelectionChanged += delegate
        {
            chinese = language.SelectedIndex == 1;
            ((TextBlock)window.FindName("Heading")).Text = "WakeMeUp";
            ((Label)window.FindName("NameLabel")).Content = tr("Computer name", "电脑名称");
            ((Label)window.FindName("MacLabel")).Content = tr("MAC address", "MAC 地址");
            ((TextBlock)window.FindName("ModeLabel")).Text = tr("Send mode", "发送方式");
            ((Label)window.FindName("PortLabel")).Content = tr("UDP port", "UDP 端口");
            ((Label)window.FindName("MaskLabel")).Content = tr("Subnet mask", "子网掩码");
            local.Content = tr("LAN broadcast", "局域网广播");
            remote.Content = tr("Internet", "互联网");
            add.Content = tr("Add computer", "新增电脑");
            save.Content = tr("Save", "保存");
            cancel.Content = tr("Cancel", "取消");
            updateAddress();
            render();
            status.Text = "";
            if (!storageReady)
                show("Saved computers could not be loaded.", "无法读取已保存的电脑。", Brushes.Firebrick);
        };
        language.SelectedIndex = 0;
        return window;
    }

    private static Button RowButton(StackPanel panel, string text, string device)
    {
        var button = new Button { Content = text, Margin = new Thickness(5, 0, 0, 0), Padding = new Thickness(9, 4, 9, 4) };
        System.Windows.Automation.AutomationProperties.SetName(button, text + " " + device);
        panel.Children.Add(button);
        return button;
    }


    private static bool IsStorageError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException
            || error is System.Xml.XmlException || error is ArgumentException || error is FormatException;
    }

    private static int Validate(string mac, string host, string mask, string port, bool local, bool chinese)
    {
        if (!Regex.IsMatch(mac.Trim(), @"\A(?:[0-9A-Fa-f]{12}|[0-9A-Fa-f]{2}([:-])(?:[0-9A-Fa-f]{2}\1){4}[0-9A-Fa-f]{2})\z"))
            throw new ArgumentException(chinese ? "请输入有效的 MAC 地址，例如 00:11:22:33:44:55。" : "Enter a valid MAC address, such as 00:11:22:33:44:55.");
        int portNumber;
        if (!int.TryParse(port.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out portNumber)
            || portNumber < 1 || portNumber > 65535)
            throw new ArgumentException(chinese ? "请输入 1 到 65535 之间的 UDP 端口。" : "Enter a UDP port from 1 to 65535.");
        ParseMask(mask.Trim(), chinese);
        host = host.Trim();
        if (ParseIPv4(host) == null && (local || Uri.CheckHostName(host) != UriHostNameType.Dns || !host.Any(char.IsLetter)))
            throw new ArgumentException(chinese
                ? (local ? "请输入有效的局域网 IPv4 地址。" : "请输入有效的域名或 IPv4 地址。")
                : (local ? "Enter a valid local IPv4 address." : "Enter a valid hostname or IPv4 address."));
        return portNumber;
    }

    internal static async Task<IPEndPoint> SendAsync(string mac, string host, string mask, string port, bool local, bool chinese)
    {
        int portNumber = Validate(mac, host, mask, port, local, chinese);
        var packet = BuildPacket(mac.Trim());
        byte[] subnet = ParseMask(mask.Trim(), chinese);
        host = host.Trim();
        IPAddress ip = ParseIPv4(host);
        if (ip == null)
        {
            IPAddress[] addresses;
            try { addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false); }
            catch (SocketException error)
            {
                throw new ArgumentException(chinese ? "无法解析域名 " + host + "。" : "Could not resolve " + host + ".", error);
            }
            ip = addresses.FirstOrDefault(item => item.AddressFamily == AddressFamily.InterNetwork);
            if (ip == null)
                throw new ArgumentException(chinese ? "此域名没有可用的 IPv4 地址。" : "This hostname has no IPv4 address.");
        }

        byte[] destination = ip.GetAddressBytes();
        for (var i = 0; i < destination.Length; i++)
            destination[i] |= (byte)~subnet[i];
        var endpoint = new IPEndPoint(new IPAddress(destination), portNumber);
        using (var client = new UdpClient(AddressFamily.InterNetwork))
        {
            client.EnableBroadcast = true;
            await client.SendAsync(packet, packet.Length, endpoint).ConfigureAwait(false);
        }
        return endpoint;
    }

    private static byte[] BuildPacket(string mac)
    {
        mac = mac.Replace(":", "").Replace("-", "");
        var packet = new byte[102];
        for (var i = 0; i < 6; i++)
        {
            packet[i] = 255;
            var octet = Convert.ToByte(mac.Substring(i * 2, 2), 16);
            for (var copy = 1; copy <= 16; copy++)
                packet[copy * 6 + i] = octet;
        }
        return packet;
    }

    private static byte[] ParseMask(string mask, bool chinese)
    {
        var address = ParseIPv4(mask);
        if (address == null)
            throw new ArgumentException(chinese ? "请输入有效的子网掩码。" : "Enter a valid subnet mask.");
        var bytes = address.GetAddressBytes();
        uint bits = 0;
        foreach (byte octet in bytes)
            bits = (bits << 8) | octet;
        uint hostBits = ~bits;
        if ((hostBits & ((ulong)hostBits + 1)) != 0)
            throw new ArgumentException(chinese ? "请输入连续的子网掩码，例如 255.255.255.0。" : "Enter a contiguous subnet mask, such as 255.255.255.0.");
        return bytes;
    }

    private static IPAddress ParseIPv4(string value)
    {
        var parts = value.Split('.');
        if (parts.Length != 4)
            return null;
        var bytes = new byte[4];
        for (var i = 0; i < parts.Length; i++)
            if (!byte.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i]))
                return null;
        return new IPAddress(bytes);
    }
}
