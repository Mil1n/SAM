/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using SAM.Shared;

namespace SAM.Game
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--batch")
            {
                if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return;
                using var input = new StreamReader(Console.OpenStandardInput(), System.Text.Encoding.ASCII);
                using var output = new StreamWriter(Console.OpenStandardOutput(), System.Text.Encoding.ASCII);
                BatchUnlock.Worker(input, output);
                return;
            }

            if (args.Length == 0)
            {
                try { Process.Start(Path.Combine(Application.StartupPath, "SAM.Picker.exe"))?.Dispose(); }
                catch (Win32Exception ex) { Startup.Error(ex.Message); }
                return;
            }

            if (!uint.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var appId) || appId == 0)
            {
                Preferences.Load();
                Startup.Error(Preferences.L("Invalid AppID.", "Некорректный AppID."));
                return;
            }

            Startup.Run(appId, client => new Manager(new SteamGame(client, appId)));
        }
    }
}
