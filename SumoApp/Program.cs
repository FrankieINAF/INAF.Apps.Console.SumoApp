using CommandLine;
using INAF.Apps.Console.SumoApp;
using INAF.Libraries.Net.Data.Readers.BinaryFiles;
using INAF.Libraries.Net.Data.Readers.BinaryFiles.Header;
using INAF.Libraries.Net.Data.Readers.Helpers;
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

        var appSettingsCheckHelper = provider.GetRequiredService<AppSettingsCheckHelper>();
        if (!appSettingsCheckHelper.validateProcedure())
            return;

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

        var logHelper = provider.GetRequiredService<LogHelper>();
        /* start tasks */
        List<Task<int>> tasks =
        [
            logHelper.startShowingLogMessagesAsync(checkResult.options.LogVerbosity),
            workerInstance.doWorkAsync(appSettingsCheckHelper.RunParams, 
                                       appSettingsCheckHelper.IOParamsModel)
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
        var parser = new Parser(configuration =>
        {
            configuration.AutoHelp = true;
            configuration.AutoVersion = true;
            configuration.EnableDashDash = true;
            configuration.CaseSensitive = false;
            configuration.IgnoreUnknownArguments = true;
            configuration.HelpWriter = Console.Error;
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
                    var assembly = Assembly.Load("GModeApp");
                    var companyAttribute = assembly.GetCustomAttribute(typeof(AssemblyCompanyAttribute));
                    Console.WriteLine($"Publisher : {((AssemblyCompanyAttribute)assembly.GetCustomAttribute(typeof(AssemblyCompanyAttribute))).Company}");
                    Console.WriteLine($"Version : {((AssemblyInformationalVersionAttribute)assembly.GetCustomAttribute(typeof(AssemblyInformationalVersionAttribute))).InformationalVersion}");
                    Console.WriteLine($"Framework version : {((TargetFrameworkAttribute)assembly.GetCustomAttribute(typeof(TargetFrameworkAttribute))).FrameworkDisplayName}");
                }
            }
        });
        result.WithParsed<Options>((options) =>
        {
            isOk = true;
            optionsObj = options;
        });

        /* 2) if args has been apparently parsed, then check the settings file existance */
        if (isOk)
        {
            if (!File.Exists(optionsObj!.SettingsPath))
            {
                Console.WriteLine("The settingspath option is incorrect. Check the passed argument");
                isOk = false;
            }
        }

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
                //.AddSingleton<SerialOrParallelHelper>()
                .AddSingleton<Worker>()
                .AddSingleton<LogHelper>()
                .AddTransient<AppSettingsCheckHelper>()
                .AddTransient<DatFileReader>()
                .AddTransient<DbscanHelper>()
                .AddTransient<EnviHeaderReader>()
                //.AddTransient<HeaderHelperFactory>()
                .AddTransient<ReadersHelper>()
                .AddTransient<Calculator>()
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