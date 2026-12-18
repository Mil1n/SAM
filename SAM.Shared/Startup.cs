using System;
using System.IO;
using System.Windows.Forms;
using SAM.API;
using static SAM.Shared.Preferences;

namespace SAM.Shared
{
    internal static class Startup
    {
        public static void Run(uint appId, Func<Client, Form> create)
        {
            Load();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (string.Equals(Steam.GetInstallPath()?.TrimEnd(Path.DirectorySeparatorChar),
                Application.StartupPath.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                Error(L("Extract SAM outside the Steam directory.", "Распакуйте SAM вне папки Steam."));
                return;
            }

            try
            {
                using var client = new Client();
                client.Initialize(appId);
                using var window = create(client);
                Application.Run(window);
            }
            catch (ClientInitializeException ex)
            {
                var message = ex.Failure switch
                {
                    ClientInitializeFailure.GetInstallPath => L("Steam installation not found.", "Не найдена папка Steam."),
                    ClientInitializeFailure.Load or ClientInitializeFailure.CreateSteamClient =>
                        L("Cannot load the Steam interface. Check the client installation.",
                            "Не удалось загрузить интерфейс Steam. Проверьте установку клиента."),
                    ClientInitializeFailure.AppIdMismatch => L("Steam returned a different AppID.", "Steam вернул другой AppID."),
                    _ => L("Start Steam, sign in and check access to the game.",
                        "Запустите Steam, войдите в аккаунт и проверьте доступ к игре.")
                };
                Error(message + Environment.NewLine + ex.Message);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException ||
                ex is EntryPointNotFoundException)
            {
                Error(L("Cannot load the x86 Steam client.", "Не удалось загрузить клиент Steam x86.") +
                    Environment.NewLine + ex.Message);
            }
        }

        public static void Error(string text) => MessageBox.Show(text, "Steam Achievement Manager",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
