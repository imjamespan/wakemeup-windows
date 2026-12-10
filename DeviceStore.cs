using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

internal sealed class Device
{
    public string Name { get; set; }
    public string Mac { get; set; }
    public string Address { get; set; }
    public string Mask { get; set; }
    public string Port { get; set; }
    public bool Local { get; set; }
}

internal sealed class DeviceStore
{
    internal const int Limit = 10;
    private readonly string path;

    internal DeviceStore(string path)
    {
        this.path = path;
    }

    internal List<Device> Load()
    {
        try
        {
            return XElement.Load(path).Elements("device").Take(Limit).Select(item => new Device
            {
                Name = (string)item.Attribute("name"),
                Mac = (string)item.Attribute("mac"),
                Address = (string)item.Attribute("address"),
                Mask = (string)item.Attribute("mask"),
                Port = (string)item.Attribute("port"),
                Local = (bool?)item.Attribute("local") ?? false
            }).ToList();
        }
        catch (FileNotFoundException) { return new List<Device>(); }
        catch (DirectoryNotFoundException) { return new List<Device>(); }
    }

    internal void Save(List<Device> devices)
    {
        if (devices.Count > Limit)
            throw new ArgumentException("Too many devices.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            new XElement("devices", devices.Select(device => new XElement("device",
                new XAttribute("name", device.Name), new XAttribute("mac", device.Mac),
                new XAttribute("address", device.Address), new XAttribute("mask", device.Mask),
                new XAttribute("port", device.Port), new XAttribute("local", device.Local)))).Save(temp);
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
