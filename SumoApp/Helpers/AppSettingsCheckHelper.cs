using INAF.Libraries.Net.ConsoleAppsCommon.Models;
using INAF.Libraries.Net.ResourcesManager;
using Microsoft.Extensions.Configuration;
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
                                      ILogger<AppSettingsCheckHelper> logger) : base(serviceProvider, configuration, logger)
        {
            textManager = new TextManager("SumoApp.Properties.Resources", assembly: typeof(AppSettingsCheckHelper).Assembly);
        }

        public override bool validateProcedure()
        {
            bool isOk = true;
            List<string> errors = new List<string>();

            /* 1) validate input settings */
            var inputFilesModel = new InputFilesModel();
            configuration.Bind("AppSettings:Input", inputFilesModel);

            (bool inputIsOk, List<string> inputErrors) inputValidationResult = validateInputSettings(inputFilesModel);
            if (!inputValidationResult.inputIsOk && inputValidationResult.inputErrors != null)
                errors.AddRange(inputValidationResult.inputErrors);

            /* 4) validate output settings */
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
                InputParamsModel.InputFilesModel = inputFilesModel;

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
                InputParamsModel.OutputFilesModel = outputFilesModel;

            return (isOk, errors);
        }
    }
}
