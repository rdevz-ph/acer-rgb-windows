using System;
using System.Windows.Forms;

namespace ControlCenterPatcher
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            var manager = new PatchManager();

            if (args != null && args.Length > 0)
            {
                return RunCli(manager, args);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(manager));
            return 0;
        }

        private static int RunCli(PatchManager manager, string[] args)
        {
            string cmd = args[0].Trim().ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "--status":
                    case "status":
                        PatchStatus st = manager.GetStatus();
                        Console.WriteLine("StorePackage: " + (st.StoreCc40Dir ?? "(not found)"));
                        Console.WriteLine("LocalCopy: " + st.LocalCc40Dir);
                        Console.WriteLine("State: " + st.State);
                        Console.WriteLine("HasBackup: " + st.HasBackup);
                        return 0;

                    case "--enable":
                    case "on":
                        manager.EnablePatch(msg => Console.WriteLine(msg));
                        return 0;

                    case "--disable":
                    case "off":
                        manager.DisablePatch(msg => Console.WriteLine(msg));
                        return 0;

                    case "--toggle":
                    case "toggle":
                        if (manager.GetStatus().State == InstallState.Patched)
                            manager.DisablePatch(msg => Console.WriteLine(msg));
                        else
                            manager.EnablePatch(msg => Console.WriteLine(msg));
                        return 0;

                    case "--launch":
                    case "launch":
                        manager.LaunchControlCenter();
                        return 0;

                    default:
                        Console.WriteLine("Usage: ControlCenterPatcher.exe [--status | --enable | --disable | --toggle | --launch]");
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Error: " + ex.Message);
                return 1;
            }
        }
    }
}
