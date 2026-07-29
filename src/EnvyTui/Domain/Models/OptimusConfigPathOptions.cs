namespace EnvyTui.Domain.Models;

public sealed class OptimusConfigPathOptions
{
    public string SysFsRootPath { get; set; } = "/sys";
    public string ModprobeDir { get; set; } = "/etc/modprobe.d";
    public string UdevRulesDir { get; set; } = "/etc/udev/rules.d";
    public string XorgConfDir { get; set; } = "/etc/X11/xorg.conf.d";
    
    public string ModprobeFileName { get; set; } = "envytui.conf";
    public string UdevFileName { get; set; } = "10-envytui.rules";
    public string XorgFileName { get; set; } = "10-envytui.conf";

    public string FullModprobePath => Path.Combine(ModprobeDir, ModprobeFileName);
    public string FullUdevPath => Path.Combine(UdevRulesDir, UdevFileName);
    public string FullXorgPath => Path.Combine(XorgConfDir, XorgFileName);
}
