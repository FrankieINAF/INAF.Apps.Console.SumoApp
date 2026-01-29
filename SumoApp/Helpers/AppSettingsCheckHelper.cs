using INAF.Libraries.Net.ConsoleAppsCommon.Models;
using INAF.Libraries.Net.ResourcesManager;
using INAF.Libraries.Net.Sumo.RunParams;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;

namespace SumoApp.Helpers
{
    public sealed class AppSettingsCheckHelper : INAF.Libraries.Net.ConsoleAppsCommon.Helpers.AppSettingsCheckHelper
    {
        private TextManager? textManager;

        public AppSettingsCheckHelper(IServiceProvider serviceProvider,
                                      IConfiguration configuration,
                                      ILogger<AppSettingsCheckHelper> logger) : base(serviceProvider, configuration, logger)
        {
            textManager = new TextManager("SumoApp.Properties.Resources", assembly: typeof(AppSettingsCheckHelper).Assembly);
        }

        public RunParams? RunParams { get; private set; }

        public override bool validateProcedure()
        {
            bool isOk = true;
            List<string> errors = new List<string>();

            /* 1) validate Sumo params */
            var sumoParamsSection = configuration.GetSection("AppSettings:SumoParams");
            if (!sumoParamsSection.Exists())
            {
                isOk = false;
                errors.Add("Configuration section 'AppSettings:SumoParams' not found in appsettings.json");
            }
            else
            {
                var sumoParams = new RunParams();
                try
                {
                    sumoParamsSection.Bind(sumoParams);

                    (bool sumoIsOk, List<string>? sumoErrors) sumoValidationResult = validateSumoParams(sumoParams);
                    if (!sumoValidationResult.sumoIsOk && sumoValidationResult.sumoErrors != null)
                        errors.AddRange(sumoValidationResult.sumoErrors);
                }
                catch (InvalidOperationException ex)
                {
                    isOk = false;
                    errors.Add($"Configuration binding error in SumoParams: {ex.Message}");
                }
            }

            /* 2) validate input settings */
            var inputFilesModel = new InputFilesModel();
            configuration.Bind("AppSettings:Input", inputFilesModel);

            (bool inputIsOk, List<string> inputErrors) inputValidationResult = validateInputSettings(inputFilesModel);
            if (!inputValidationResult.inputIsOk && inputValidationResult.inputErrors != null)
                errors.AddRange(inputValidationResult.inputErrors);

            /* 3) validate output settings */
            (bool outputIsOk, List<string> outputErrors) outputValidationResult = validateOuputSettings();
            if (!outputValidationResult.outputIsOk)
                errors.AddRange(outputValidationResult.outputErrors);

            if (errors.Count > 0)
            {
                isOk = false;

                foreach (var error in errors)
                    logger.LogError(error);
            }

            return isOk;
        }

        private (bool isOk, List<string>? propertiesValidation) validateSumoParams(RunParams sumoParams)
        {
            bool isOk = true;
            List<string>? exMsgs = new List<string>();

            // Create an instance of RunParamsValidator
            RunParamsValidator validator = new RunParamsValidator();

            // Validate the instance of RunParams
            FluentValidation.Results.ValidationResult results = validator.Validate(sumoParams);
            if (results.IsValid)
            {
                RunParams = sumoParams;

                (bool isOk, List<string> exMsgs) phase1Result = tryValidatePhase1(sumoParams.Phase1);
                if (!phase1Result.isOk)
                {
                    isOk = false;
                    exMsgs.AddRange(phase1Result.exMsgs);
                }

                (bool isOk, List<string> exMsgs) phase2Result = tryValidatePhase2(sumoParams.Phase2);
                if (!phase2Result.isOk)
                {
                    isOk = false;
                    exMsgs.AddRange(phase2Result.exMsgs);
                }
            }
            else
            {
                isOk = false;
                exMsgs = new List<string>();
                foreach (var failure in results.Errors)
                {
                    exMsgs.Add($"Property {failure.PropertyName} failed validation. Error was: {failure.ErrorMessage}");
                }
            }

            return (isOk, exMsgs);
        }

        private (bool isOk, List<string> exMsgs) tryValidatePhase1(Phase1Model? phase1Model)
        {
            bool isOk = true;
            List<string> exMsgs = new List<string>(); 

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

                Phase1Validator phase1Validator = new Phase1Validator();
                FluentValidation.Results.ValidationResult phase1Results = phase1Validator.Validate(phase1Model);
                if (!phase1Results.IsValid)
                {
                    isOk = false;
                    foreach (var failure in phase1Results.Errors)
                    {
                        exMsgs.Add($"Phase1 - Property {failure.PropertyName} failed validation. Error was: {failure.ErrorMessage}");
                    }
                }
            }
            else
            {
                isOk = false;
                exMsgs.Add($"Phase1 item not found in SumoParams");
            }

            return (isOk, exMsgs);
        }

        private (bool isOk, List<string> exMsgs) tryValidatePhase2(Phase2Model? phase2Model)
        {
            bool isOk = true;
            List<string> exMsgs = new List<string>();

            if (phase2Model != null)
            {
                Phase2Validator phase2Validator = new Phase2Validator();
                FluentValidation.Results.ValidationResult phase2Results = phase2Validator.Validate(phase2Model);
                if (!phase2Results.IsValid)
                {
                    isOk = false;
                    foreach (var failure in phase2Results.Errors)
                    {
                        exMsgs.Add($"Phase2 - Property {failure.PropertyName} failed validation. Error was: {failure.ErrorMessage}");
                    }
                }
            }
            else
            {
                isOk = false;
                exMsgs.Add($"Phase2 item not found in SumoParams");
            }

            return (isOk, exMsgs);
        }

        [RequiresUnreferencedCode("Calls System.ComponentModel.DataAnnotations.ValidationContext.ValidationContext(Object)")]
        public override (bool isOk, List<string> errors) validateInputSettings(InputFilesModel inputFilesModel)
        {
            bool isOk = true;
            List<string> errors = new List<string>();

            var context = new ValidationContext(inputFilesModel);

            ICollection<ValidationResult> propertiesValidation = new List<ValidationResult>();
            isOk = Validator.TryValidateObject(inputFilesModel, context, propertiesValidation, validateAllProperties: true);
            if (!isOk)
                errors.AddRange(propertiesValidation.Select(x => x.ErrorMessage));
            else
            {
                /* check wheter data file exists or not */
                string dataFilepath = Path.Combine(inputFilesModel.FolderPath, inputFilesModel.DataFilename);
                if (!File.Exists(dataFilepath))
                {
                    isOk = false;
                    if (textManager != null)
                        errors.Add(textManager!.getText("InputTableFileNotExistantErrorMessage").Replace("r_v", dataFilepath));
                }

                /* check wheter errors file exists or not (when provided) */
                string errorsFilepath = Path.Combine(inputFilesModel.FolderPath, inputFilesModel.ErrorsFilename);
                if (!string.IsNullOrEmpty(inputFilesModel.ErrorsFilename) && !File.Exists(errorsFilepath))
                {
                    isOk = false;
                    if (textManager != null)
                        errors.Add(textManager!.getText("InputErrorsFileNotExistantErrorMessage").Replace("r_v", errorsFilepath));
                }
            }

            if (isOk)
                IOParamsModel.InputFilesModel = inputFilesModel;

            return (isOk, errors);
        }

        public override (bool isOk, List<string> errors) validateOuputSettings()
        {
            bool isOk = true;
            List<string> errors = new List<string>();

            var outputFilesModel = new OutputFilesModel();
            configuration.Bind("AppSettings:Output", outputFilesModel);

            var context = new ValidationContext(outputFilesModel);

            ICollection<ValidationResult> propertiesValidation = new List<ValidationResult>();
            isOk = Validator.TryValidateObject(outputFilesModel, context, propertiesValidation, validateAllProperties: true);
            if (!isOk)
                errors.AddRange(propertiesValidation.Select(x => x.ErrorMessage));
            else
            {
                if (!Directory.Exists(outputFilesModel.Path))
                {
                    isOk = false;
                    if (textManager != null)
                        errors.Add(textManager!.getText("OutputPathNotExistantErrorMessage"));
                }
            }

            if (isOk)
                IOParamsModel.OutputFilesModel = outputFilesModel;

            return (isOk, errors);
        }
    }
}
