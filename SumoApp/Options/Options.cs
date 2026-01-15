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

        [Option('p', "phase", Required = false, Separator = '=', HelpText = "Phase of the Sumo application to execute. Allowed values: 1, 2")]
        public int Phase { get; set; } = 1;

        [Option('c', "continuewithphase2", Required = false, Separator = '=', HelpText = "Indicates whether to continue with Phase 2 after completing Phase 1. Allowed values: true, false")]
        public bool ContinueWithPhase2 { get; set; } = true;

        public static Options CreateEmpty()
        {
            return new Options();
        }
    }
}
