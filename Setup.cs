// One-file installer: the mod and the menu window are packed inside this exe. C# 5 only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

public class Setup : Form
{
    private const string AppName = "Kronzie for My Garage";
    private readonly TextBox folderBox = new TextBox();
    private readonly Label status = new Label();

    private static string InstallDir
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs" + Path.DirectorySeparatorChar + AppName); }
    }

    private static string MenuExe { get { return Path.Combine(InstallDir, AppName + ".exe"); } }

    private static string Shortcut(Environment.SpecialFolder where)
    {
        return Path.Combine(Environment.GetFolderPath(where), AppName + ".lnk");
    }

    private Setup()
    {
        Text = AppName + " Setup";
        ClientSize = new Size(520, 330);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        PictureBox logo = new PictureBox();
        logo.SetBounds(175, 10, 170, 100);
        using (Bitmap art = new Bitmap(Resource("background.png")))
            logo.Image = art.Clone(new Rectangle(0, 0, 169, 100), art.PixelFormat);
        logo.SizeMode = PictureBoxSizeMode.CenterImage;
        Controls.Add(logo);

        Label heading = new Label();
        heading.Text = "My Garage folder";
        heading.SetBounds(20, 124, 480, 22);
        Controls.Add(heading);

        folderBox.SetBounds(20, 150, 370, 28);
        folderBox.BackColor = Color.FromArgb(40, 40, 44);
        folderBox.ForeColor = Color.White;
        folderBox.BorderStyle = BorderStyle.FixedSingle;
        folderBox.Text = FindGame();
        Controls.Add(folderBox);
        MakeButton("Browse...", 400, 147, 100, Browse);

        Button install = MakeButton("Install", 20, 198, 350, Install);
        install.BackColor = Color.White;
        install.ForeColor = Color.Black;
        install.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        AcceptButton = install;
        MakeButton("Uninstall", 380, 198, 120, Uninstall);

        status.SetBounds(20, 248, 480, 70);
        status.ForeColor = Color.FromArgb(170, 170, 175);
        Controls.Add(status);
        Say(folderBox.Text.Length > 0
            ? "Close the game, then press Install."
            : "Couldn't find My Garage. Press Browse and pick its folder (in Steam: Manage, Browse local files).");
    }

    private Button MakeButton(string text, int x, int y, int width, Action click)
    {
        Button button = new Button();
        button.Text = text;
        button.SetBounds(x, y, width, 34);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = Color.FromArgb(40, 40, 44);
        button.ForeColor = Color.White;
        button.Click += delegate { click(); };
        Controls.Add(button);
        return button;
    }

    private void Say(string text) { status.Text = text; }

    private static Stream Resource(string name)
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }

    private static void Unpack(string name, string path)
    {
        using (Stream from = Resource(name))
        using (FileStream to = File.Create(path))
            from.CopyTo(to);
    }

    private static bool IsGame(string folder)
    {
        return folder.Length > 0 && File.Exists(Path.Combine(folder,
            Path.Combine("My Garage_Data", Path.Combine("Managed", "Assembly-CSharp.dll"))));
    }

    // Looks in every Steam library, then in the usual folders.
    private static string FindGame()
    {
        List<string> libraries = new List<string>();
        try
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam != null)
            {
                libraries.Add(steam.Replace('/', '\\'));
                string list = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(list))
                    foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\""))
                        libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
        }
        catch (Exception) { } // no registry access or unreadable list; try the usual folders

        libraries.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        foreach (char drive in "CDEFGH")
        {
            libraries.Add(drive + @":\SteamLibrary");
            libraries.Add(drive + @":\Steam");
            libraries.Add(drive + @":\Program Files\Steam");
        }
        foreach (string library in libraries)
        {
            string game = Path.Combine(library, Path.Combine("steamapps", Path.Combine("common", "My Garage")));
            if (IsGame(game)) return game;
        }
        return "";
    }

    private void Browse()
    {
        using (FolderBrowserDialog dialog = new FolderBrowserDialog())
        {
            dialog.Description = "Pick the My Garage folder";
            if (dialog.ShowDialog(this) == DialogResult.OK) folderBox.Text = dialog.SelectedPath;
        }
    }

    private string GameFolder { get { return folderBox.Text.Trim().Trim('"'); } }

    private void Install()
    {
        string game = GameFolder;
        if (!IsGame(game)) { Say("That isn't the My Garage folder. It's the one that contains My Garage_Data."); return; }
        string mods = Path.Combine(game, "Mods");
        if (!File.Exists(Path.Combine(mods, "_SimplePartLoader.dll")))
        {
            Say("ModUtils isn't installed. Install ModUtils first, then run this setup again.");
            return;
        }
        try
        {
            Unpack("GarageModMenu.dll", Path.Combine(mods, "GarageModMenu.dll"));
            Directory.CreateDirectory(InstallDir);
            Unpack("menu.exe", MenuExe);
        }
        catch (IOException) { Say("A file is in use. Close the game and the menu window, then press Install again."); return; }
        catch (UnauthorizedAccessException) { Say("Windows blocked the copy. Right-click this setup and choose Run as administrator."); return; }

        bool shortcuts = MakeShortcut(Shortcut(Environment.SpecialFolder.DesktopDirectory))
            & MakeShortcut(Shortcut(Environment.SpecialFolder.Programs));
        Say(shortcuts
            ? "Installed. Start the game, load your save, then open \"" + AppName + "\" from your desktop."
            : "Installed, but a shortcut couldn't be made. The menu is here: " + MenuExe);
    }

    private static bool MakeShortcut(string path)
    {
        try
        {
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(type);
            object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
            link.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { MenuExe });
            link.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { InstallDir });
            link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            return true;
        }
        catch (Exception) { return false; }
    }

    // Removes only the files this setup put there.
    private void Uninstall()
    {
        string game = GameFolder;
        if (!IsGame(game)) { Say("Pick the My Garage folder first, so the mod can be removed from it."); return; }
        try
        {
            File.Delete(Path.Combine(game, Path.Combine("Mods", "GarageModMenu.dll")));
            File.Delete(MenuExe);
            File.Delete(Shortcut(Environment.SpecialFolder.DesktopDirectory));
            File.Delete(Shortcut(Environment.SpecialFolder.Programs));
            if (Directory.Exists(InstallDir) && Directory.GetFileSystemEntries(InstallDir).Length == 0)
                Directory.Delete(InstallDir);
            Say("Uninstalled.");
        }
        catch (IOException) { Say("A file is in use. Close the game and the menu window, then try again."); }
        catch (UnauthorizedAccessException) { Say("Windows blocked it. Close the game and the menu window, or run this as administrator."); }
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new Setup());
    }
}
