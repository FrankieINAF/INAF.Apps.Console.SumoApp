using CommandLine;
using static INAF.Libraries.Net.Log.Values.Enums;

namespace SumoApp.Options
{
    internal class Options
    {
        [Option('s', "settingspath", Required = true, Separator = '=', HelpText = "Complete path to the settings file")]
        public string SettingsPath { get; set; } = string.Empty;

        [Option('v', "verbosity", Required = false, Separator = '=', HelpText = "Level of verbosity of log during app execution. Allowed values: None, Minimal, Verbose")]
        public LogVerbosity LogVerbosity { get; set; } = LogVerbosity.None;

        public static Options CreateEmpty()
        {
            return new Options();
        }
    }
}
