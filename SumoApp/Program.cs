using CommandLine;
using INAF.Apps.Console.SumoApp;
using INAF.Libraries.Net.Data.Readers.BinaryFiles;
using INAF.Libraries.Net.Data.Readers.BinaryFiles.Header;
using INAF.Libraries.Net.Data.Readers.Helpers;
using INAF.Libraries.Net.Extensions;
using INAF.Libraries.Net.Log;
using INAF.Libraries.Net.Math.Clustering;
using INAF.Libraries.Net.Sumo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using SumoApp.Helpers;
using SumoApp.Options;
using System.Reflection;
using System.Runtime.Versioning;

public static partial class Program
{
    public static async Task Main(string[] args)
    {
        (bool isOk, Options? options) checkResult = CheckArgs(args);
        if (!checkResult.isOk)
        {
            //Console.WriteLine("Error(s) occurred while checking passed arguments. Execution aborted.");
            return;
        }

        IHost? host = null;
        try
        {
            host = CreateDefaultBuilder(checkResult.options!.SettingsPath).Build();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"{ex.Message} - {ex.InnerException?.Message}");
            return;
        }
        using IServiceScope serviceScope = host.Services.CreateScope();
        IServiceProvider provider = serviceScope.ServiceProvider;

        var logHelper = provider.GetRequiredService<LogHelper>();

        var appSettingsCheckHelper = provider.GetRequiredService<AppSettingsCheckHelper>();
        if (!appSettingsCheckHelper.validateProcedure())
            return;
        else
        {
            if (appSettingsCheckHelper.CheckMessages.IsAny())
            {
                foreach (var error in appSettingsCheckHelper.CheckMessages)
                {
                    switch (error.LogMessageType)
                    {
                        case INAF.Libraries.Net.Log.Values.Enums.LogMessageType.Warning:
                            logHelper.LogWarning(error.Message);
                            break;
                        case INAF.Libraries.Net.Log.Values.Enums.LogMessageType.Info:
                            logHelper.LogInformation(error.Message);
                            break;
                    }
                }
            }
        }

        if (appSettingsCheckHelper.RunParams == null)
        {
            Console.WriteLine("Run parameters are null. Execution aborted.");
            return;
        }

        if (appSettingsCheckHelper.IOParamsModel == null)
        {
            Console.WriteLine("Input parameters model is null. Execution aborted.");
            return;
        }

        var workerInstance = provider.GetRequiredService<Worker>();

        
        /* start tasks */
        List<Task<int>> tasks =
        [
            logHelper.startShowingLogMessagesAsync(checkResult.options.LogVerbosity),
            workerInstance.doWorkAsync(appSettingsCheckHelper.RunParams, 
                                       appSettingsCheckHelper.IOParamsModel,
                                       checkResult.options.Phase,
                                       checkResult.options.ContinueWithPhase2)
        ];

        /* wait for end of all of tasks */
        int[] results = await Task.WhenAll(tasks);

        /* show error message id 'doWorkAsync' task failed */
        if (results[1] > 0)
            Console.WriteLine("An error occurred while executing the app. Execution aborted.");
    }

    static (bool isOk, Options? options) CheckArgs(string[] args)
    {
        bool isOk = true;
        Options? optionsObj = null;

        /* 1) check args values */
        var parser = new Parser(settings =>
        {
            settings.AutoHelp = true;
            settings.AutoVersion = true;
            settings.EnableDashDash = true;
            settings.CaseSensitive = false;
            settings.IgnoreUnknownArguments = true;
            settings.HelpWriter = Console.Error;
        });
        var result = parser.ParseArguments<Options>(args);
        result.WithNotParsed((errors) =>
        {
            isOk = false;
            optionsObj = Options.CreateEmpty();
            if (errors.Any(x => x is HelpRequestedError || x is VersionRequestedError))
            {
                isOk = false;

                if (errors.Any(x => x is VersionRequestedError))
                {
                    var assembly = Assembly.Load("SumoApp");
                    if (assembly == null)
                        return;
                    var companyAttribute = assembly.GetCustomAttribute(typeof(AssemblyCompanyAttribute));
                    Attribute? company = assembly.GetCustomAttribute(typeof(AssemblyCompanyAttribute));
                    if (company != null)
                        Console.WriteLine($"Publisher : {((AssemblyCompanyAttribute)company).Company}");
                    Attribute? version = assembly.GetCustomAttribute(typeof(AssemblyInformationalVersionAttribute));
                    if (version != null)
                        Console.WriteLine($"Version : {((AssemblyInformationalVersionAttribute)version).InformationalVersion}");
                    Attribute? framework = assembly.GetCustomAttribute(typeof(TargetFrameworkAttribute));
                    if (framework != null)
                        Console.WriteLine($"Framework version : {((TargetFrameworkAttribute)framework).FrameworkDisplayName}");
                }
            }
        });
        result.WithParsed<Options>((options) =>
        {
            if (options.Phase != 1 && options.Phase != 2)
            {
                Console.WriteLine("The phase option is incorrect. Allowed values are: 1, 2");
                isOk = false;
                return;
            }

            if (!File.Exists(options!.SettingsPath))
            {
                Console.WriteLine("The settingspath option is incorrect. Check the passed argument");
                isOk = false;
                return;
            }

            isOk = true;
            optionsObj = options;
        });

        return (isOk, optionsObj);
    }

    static IHostBuilder CreateDefaultBuilder(string settingsFilePath)
    {
        return Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(app =>
            {
                app.Sources.Clear();
                app.AddJsonFile(settingsFilePath, optional: false, reloadOnChange: true);
            })
            .ConfigureServices((hostContext, services) =>
            {
                services
                .AddSingleton<LogHelper>()
                .AddSingleton<PhasesCommonItems>()
                .AddSingleton<Worker>()

                .AddTransient<AppSettingsCheckHelper>()
                .AddTransient<DatFileReader>()
                .AddTransient<DbscanHelper>()
                .AddTransient<EnviHeaderReader>()
                .AddTransient<Phase1Manager>()
                .AddTransient<Phase2Manager>()
                .AddTransient<ReadersHelper>()
                .AddLogging((configure) =>
                {
                    configure.ClearProviders();
                    configure.AddSerilog(CreateLogger(hostContext.Configuration.GetSection("AppSettings:Output:Path").Value ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), dispose: true);
                });

            });
    }

    static Logger CreateLogger(string logFilepath)
    {
        string logpath = Path.Combine(logFilepath, "SumoApp_.log");
        string outputTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss zzz} [{Level:u3}] {Message:j} {NewLine}";

        return new LoggerConfiguration()
           .MinimumLevel.Information()
           .WriteTo.Console(outputTemplate: outputTemplate)
           .WriteTo.File(outputTemplate: outputTemplate,
                         path: logpath,
                         rollingInterval: RollingInterval.Day,
                         fileSizeLimitBytes: 2147483648,
                         retainedFileCountLimit: 5)
           .CreateLogger();
    }
}