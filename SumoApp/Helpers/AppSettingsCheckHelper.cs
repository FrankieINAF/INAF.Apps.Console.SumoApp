using INAF.Libraries.Net.ConsoleAppsCommon.Models;
using INAF.Libraries.Net.Data.Readers.Helpers;
using INAF.Libraries.Net.Extensions;
using INAF.Libraries.Net.Log;
using INAF.Libraries.Net.Log.Models.Message;
using INAF.Libraries.Net.Log.Values;
using INAF.Libraries.Net.ResourcesManager;
using INAF.Libraries.Net.Sumo.RunParams;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace SumoApp.Helpers
{
    public sealed class AppSettingsCheckHelper : INAF.Libraries.Net.ConsoleAppsCommon.Helpers.AppSettingsCheckHelper
    {
        private TextManager? textManager;

        public AppSettingsCheckHelper(IServiceProvider serviceProvider,
                                      IConfiguration configuration,
                                      LogHelper logHelper) : base(serviceProvider, configuration, logHelper)
        {
            textManager = new TextManager("INAF.Libraries.Net.ConsoleAppsCommon.Resources.Resources", assembly: typeof(INAF.Libraries.Net.ConsoleAppsCommon.Helpers.AppSettingsCheckHelper).Assembly);
            IOParamsModel = new INAF.Libraries.Net.Sumo.Models.IOParamsModel();
            CheckMessages = new List<LogMessage>();
        }

        public List<LogMessage> CheckMessages { get; private set; }

        public new INAF.Libraries.Net.Sumo.Models.IOParamsModel IOParamsModel { get; private set; }

        public RunParams? RunParams { get; private set; }

        public override (bool isOk, List<LogMessage> checkMessages) validateProcedure()
        {
            bool isOk = true;

            /* 1) validate input settings */
            var inputFilesModel = new InputFilesModel();
            configuration.Bind("AppSettings:Input", inputFilesModel);

            (bool inputIsOk, List<LogMessage> inputErrors) inputValidationResult = validateInputFilesSettings(inputFilesModel);
            if (!inputValidationResult.inputIsOk && inputValidationResult.inputErrors != null)
                CheckMessages.AddRange(inputValidationResult.inputErrors);

            /* 2) validate output settings */
            (bool outputIsOk, List<LogMessage> outputErrors) outputValidationResult = validateOuputSettings();
            if (!outputValidationResult.outputIsOk)
                CheckMessages.AddRange(outputValidationResult.outputErrors);

            /* 3) validate Sumo params */
            var sumoParamsSection = configuration.GetSection("AppSettings:SumoParams");
            if (!sumoParamsSection.Exists())
            {
                isOk = false;
                CheckMessages.Add(LogMessage.ErrorMessage("Configuration section 'AppSettings:SumoParams' not found in json settings file"));
            }
            else
            {
                var sumoParams = new RunParams();
                try
                {
                    sumoParamsSection.Bind(sumoParams);

                    (bool sumoIsOk, List<LogMessage>? checkMessages) sumoValidationResult = validateSumoParams(sumoParams, inputFilesModel.FolderPath);
                    if (sumoValidationResult.checkMessages.IsAny())
                        CheckMessages.AddRange(sumoValidationResult.checkMessages!);
                }
                catch (InvalidOperationException ex)
                {
                    isOk = false;
                    CheckMessages.Add(LogMessage.ErrorMessage($"Configuration binding error in SumoParams: {ex.Message}"));
                }
            }

            isOk = !CheckMessages.Any(x => x.LogMessageType == Enums.LogMessageType.Error);

            return (isOk, CheckMessages);
        }

        private (bool isOk, List<LogMessage>? propertiesValidation) validateSumoParams(RunParams sumoParams, string inputFolderPath)
        {
            bool isOk = true;
            List<LogMessage>? checkMessages = new List<LogMessage>();

            // Create an instance of RunParamsValidator
            RunParamsValidator validator = new RunParamsValidator();

            // Validate the instance of RunParams
            FluentValidation.Results.ValidationResult results = validator.Validate(sumoParams);
            if (results.IsValid)
            {
                RunParams = sumoParams;

                (bool isOk, List<LogMessage> checkMessages) phase1Result = tryValidatePhase1(sumoParams.Phase1);
                if (!phase1Result.isOk)
                    isOk = false;
                checkMessages.AddRange(phase1Result.checkMessages);

                (bool isOk, List<LogMessage> checkMessages) phase2Result = tryValidatePhase2(sumoParams.Phase2, inputFolderPath);
                if (!phase2Result.isOk)
                    isOk = false;
                checkMessages.AddRange(phase2Result.checkMessages);
            }
            else
            {
                isOk = false;
                checkMessages = new List<LogMessage>();
                foreach (var failure in results.Errors)
                {
                    checkMessages.Add(LogMessage.ErrorMessage($"Property {failure.PropertyName} failed validation. Error was: {failure.ErrorMessage}"));
                }
            }

            return (isOk, checkMessages);
        }

        private (bool isOk, List<LogMessage> exMsgs) tryValidatePhase1(Phase1Model? phase1Model)
        {
            bool isOk = true;
            List<LogMessage> exMsgs = new List<LogMessage>();

            if (phase1Model != null)
            {
                /* Check and set defaults for HistogramsDims if Width or Height is 0 */
                if (phase1Model.HistogramsDims != null)
                {
                    if (phase1Model.HistogramsDims.Width == 0)
                        phase1Model.HistogramsDims.Width = ImageDims.DefaultWidth;

                    if (phase1Model.HistogramsDims.Height == 0)
                        phase1Model.HistogramsDims.Height = ImageDims.DefaultHeight;

                    if (phase1Model.HistogramsDims.FontSize == 0)
                        phase1Model.HistogramsDims.FontSize = ImageDims.DefaultFontSize;
                }
                else
                {
                    var histogramsDims = new ImageDims
                    {
                        Width = ImageDims.DefaultWidth,
                        Height = ImageDims.DefaultHeight,
                        FontSize = ImageDims.DefaultFontSize
                    };
                    phase1Model.HistogramsDims = histogramsDims;
                }

                /* Check and set defaults for ScatterPlotsDims if Width or Height is 0 */
                if (phase1Model.ScatterPlotsDims != null)
                {
                    if (phase1Model.ScatterPlotsDims.Width == 0)
                        phase1Model.ScatterPlotsDims.Width = ImageDims.DefaultWidth;

                    if (phase1Model.ScatterPlotsDims.Height == 0)
                        phase1Model.ScatterPlotsDims.Height = ImageDims.DefaultHeight;

                    if (phase1Model.ScatterPlotsDims.FontSize == 0)
                        phase1Model.ScatterPlotsDims.FontSize = ImageDims.DefaultFontSize;
                }
                else
                {
                    var scatterPlotsDims = new ImageDims
                    {
                        Width = ImageDims.DefaultWidth,
                        Height = ImageDims.DefaultHeight,
                        FontSize = ImageDims.DefaultFontSize
                    };
                    phase1Model.ScatterPlotsDims = scatterPlotsDims;
                }

                /* Check and set defaults for MergedImagesDims if Width or Height is 0 */
                if (phase1Model.MergedImagesDims != null)
                {
                    if (phase1Model.MergedImagesDims.Width == 0)
                        phase1Model.MergedImagesDims.Width = ImageDims.DefaultMergedImageWidth;

                    if (phase1Model.MergedImagesDims.Height == 0)
                        phase1Model.MergedImagesDims.Height = ImageDims.DefaultMergedImageHeight;

                    if (phase1Model.MergedImagesDims.FontSize == 0)
                        phase1Model.MergedImagesDims.FontSize = ImageDims.DefaultFontSize;
                }
                else
                {
                    var mergedImagesDims = new ImageDims
                    {
                        Width = ImageDims.DefaultMergedImageWidth,
                        Height = ImageDims.DefaultMergedImageHeight,
                        FontSize = ImageDims.DefaultFontSize
                    };
                    phase1Model.MergedImagesDims = mergedImagesDims;
                }

                Phase1Validator phase1Validator = new Phase1Validator();
                FluentValidation.Results.ValidationResult phase1Results = phase1Validator.Validate(phase1Model);
                if (!phase1Results.IsValid)
                {
                    isOk = false;
                    foreach (var failure in phase1Results.Errors)
                    {
                        exMsgs.Add(LogMessage.ErrorMessage($"Phase1 - Property {failure.PropertyName} failed validation. Error was: {failure.ErrorMessage}"));
                    }
                }
            }
            else
            {
                isOk = false;
                exMsgs.Add(LogMessage.ErrorMessage("Phase1 item not found in SumoParams"));
            }

            return (isOk, exMsgs);
        }

        private (bool isOk, List<LogMessage> exMsgs) tryValidatePhase2(Phase2Model? phase2Model,
                                                                       string inputFolderPath)
        {
            bool isOk = true;
            List<LogMessage> checkMessages = new List<LogMessage>();

            if (phase2Model != null)
            {
                /* Check and set defaults for HistogramsDims if Width or Height is 0 */
                if (phase2Model.AverageProfilesImagesDims != null)
                {
                    if (phase2Model.AverageProfilesImagesDims.Width == 0)
                        phase2Model.AverageProfilesImagesDims.Width = ImageDims.DefaultWidth;

                    if (phase2Model.AverageProfilesImagesDims.Height == 0)
                        phase2Model.AverageProfilesImagesDims.Height = ImageDims.DefaultHeight;

                    if (phase2Model.AverageProfilesImagesDims.FontSize == 0)
                        phase2Model.AverageProfilesImagesDims.FontSize = ImageDims.DefaultFontSize;
                }
                else
                {
                    var averageProfilesImagesDims = new ImageDims
                    {
                        Width = ImageDims.DefaultWidth,
                        Height = ImageDims.DefaultHeight,
                        FontSize = ImageDims.DefaultFontSize
                    };
                    phase2Model.AverageProfilesImagesDims = averageProfilesImagesDims;
                }

                Phase2Validator phase2Validator = new Phase2Validator();
                FluentValidation.Results.ValidationResult phase2Results = phase2Validator.Validate(phase2Model);
                if (!phase2Results.IsValid)
                {
                    isOk = false;
                    foreach (var failure in phase2Results.Errors)
                    {
                        checkMessages.Add(LogMessage.ErrorMessage($"Phase2 - Property {failure.PropertyName} failed validation. Error was: {failure.ErrorMessage}"));
                    }
                }

                /* 2) validate input settings */
                if (phase2Model.Input == null)
                {
                    isOk = false;
                    checkMessages.Add(LogMessage.ErrorMessage("Input item not found in Phase2 section of SumoParams"));
                }
                else
                {
                    (bool inputIsOk, List<LogMessage> checkMessages) inputValidationResult = validateMainInputFilesSettings(phase2Model.Input, inputFolderPath);
                    if (inputValidationResult.checkMessages.IsAny())
                        checkMessages.AddRange(inputValidationResult.checkMessages);
                }
            }
            else
            {
                isOk = false;
                checkMessages.Add(LogMessage.ErrorMessage("Phase2 item not found in SumoParams"));
            }

            return (isOk, checkMessages);
        }

        [RequiresUnreferencedCode("Calls System.ComponentModel.DataAnnotations.ValidationContext.ValidationContext(Object)")]
        public override (bool isOk, List<LogMessage> errors) validateMainInputFilesSettings(MainInputFilesModel mainInputFilesModel,
                                                                                            string inputFolderPath)
        {
            bool isOk = true;
            List<LogMessage> checkMessages = new List<LogMessage>();

            TextManager phase2TextManager = new TextManager("INAF.Libraries.Net.Sumo.Resources.Resources", assembly: typeof(INAF.Libraries.Net.Sumo.Models.IOParamsModel).Assembly);

            var context = new ValidationContext(mainInputFilesModel);

            ICollection<ValidationResult> propertiesValidation = new List<ValidationResult>();
            isOk = Validator.TryValidateObject(mainInputFilesModel, context, propertiesValidation, validateAllProperties: true);
            if (!isOk)
                checkMessages.AddRange(propertiesValidation.Select(x => LogMessage.ErrorMessage(x.ErrorMessage!)));
            else
            {
                string datFilepath = string.Empty;
                /* check wheter dat file exists or not */
                if (string.IsNullOrEmpty(mainInputFilesModel.DatFilename))
                {
                    checkMessages.Add(LogMessage.WarningMessage(phase2TextManager!.getText("DataFileEmptyWarningMessage")));
                    var readersHelper = serviceProvider.GetRequiredService<ReadersHelper>();
                    var headerFilepath = Path.Combine(inputFolderPath, mainInputFilesModel.HeaderFilename);
                    datFilepath = readersHelper.tryGuessDataFilepath(headerFilepath);
                }
                else
                    datFilepath = Path.Combine(inputFolderPath, mainInputFilesModel.DatFilename);

                if (!File.Exists(datFilepath))
                {
                    isOk = false;
                    if (textManager != null)
                        checkMessages.Add(LogMessage.ErrorMessage(textManager!.getText("DataFileNotExistantErrorMessage").Replace("r_v", datFilepath)));
                }

            }

            if (isOk)
                IOParamsModel.MainInputFilesModel = mainInputFilesModel;

            return (isOk, checkMessages);
        }

        [RequiresUnreferencedCode("Calls System.ComponentModel.DataAnnotations.ValidationContext.ValidationContext(Object)")]
        public override (bool isOk, List<LogMessage> errors) validateInputFilesSettings(InputFilesModel inputFilesModel)
        {
            bool isOk = true;
            List<LogMessage> checkMessages = new List<LogMessage>();

            var context = new ValidationContext(inputFilesModel);

            ICollection<ValidationResult> propertiesValidation = new List<ValidationResult>();
            isOk = Validator.TryValidateObject(inputFilesModel, context, propertiesValidation, validateAllProperties: true);
            if (!isOk)
                checkMessages.AddRange(propertiesValidation.Select(x => LogMessage.ErrorMessage(x.ErrorMessage!)));
            else
            {
                /* check wheter header file exists or not */
                string headerFilepath = Path.Combine(inputFilesModel.FolderPath, inputFilesModel.HeaderFilename);
                if (!File.Exists(headerFilepath))
                {
                    isOk = false;
                    if (textManager != null)
                        checkMessages.Add(LogMessage.ErrorMessage(textManager!.getText("HeaderFileNotExistantErrorMessage").Replace("r_v", headerFilepath)));
                }

                /* check wheter dat file exists or not */
                if (string.IsNullOrEmpty(inputFilesModel.DatFilename))
                    checkMessages.Add(LogMessage.WarningMessage(textManager!.getText("DataFileEmptyWarningMessage")));
                else
                {
                    string datFilepath = Path.Combine(inputFilesModel.FolderPath, inputFilesModel.DatFilename);
                    if (!File.Exists(datFilepath))
                    {
                        isOk = false;
                        if (textManager != null)
                            checkMessages.Add(LogMessage.ErrorMessage(textManager!.getText("DataFileNotExistantErrorMessage").Replace("r_v", datFilepath)));
                    }
                }

                /* check wheter errors file exists or not (when provided) */
                string errorsFilepath = Path.Combine(inputFilesModel.FolderPath, inputFilesModel.ErrorsFilename);
                if (!string.IsNullOrEmpty(inputFilesModel.ErrorsFilename) && !File.Exists(errorsFilepath))
                {
                    isOk = false;
                    if (textManager != null)
                        checkMessages.Add(LogMessage.ErrorMessage(textManager!.getText("InputErrorsFileNotExistantErrorMessage").Replace("r_v", errorsFilepath)));
                }
            }

            if (isOk)
                IOParamsModel.InputFilesModel = inputFilesModel;

            return (isOk, checkMessages);
        }

        public override (bool isOk, List<LogMessage> errors) validateOuputSettings()
        {
            bool isOk = true;
            List<LogMessage> errors = new List<LogMessage>();

            var outputFilesModel = new OutputFilesModel();
            configuration.Bind("AppSettings:Output", outputFilesModel);

            var context = new ValidationContext(outputFilesModel);

            ICollection<ValidationResult> propertiesValidation = new List<ValidationResult>();
            isOk = Validator.TryValidateObject(outputFilesModel, context, propertiesValidation, validateAllProperties: true);
            if (!isOk)
                errors.AddRange(propertiesValidation.Select(x => LogMessage.ErrorMessage(x.ErrorMessage!)));
            else
            {
                if (!Directory.Exists(outputFilesModel.Path))
                {
                    isOk = false;
                    if (textManager != null)
                        errors.Add(LogMessage.ErrorMessage(textManager!.getText("OutputPathNotExistantErrorMessage")));
                }
            }

            if (isOk)
                IOParamsModel.OutputFilesModel = outputFilesModel;

            return (isOk, errors);
        }
    }
}
