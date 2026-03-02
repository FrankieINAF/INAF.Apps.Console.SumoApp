using INAF.Libraries.Net.ConsoleAppsCommon.Models;
using INAF.Libraries.Net.Data.Qubes;
using INAF.Libraries.Net.Data.Qubes.Header;
using INAF.Libraries.Net.Data.Readers.Helpers;
using INAF.Libraries.Net.Extensions;
using INAF.Libraries.Net.Log;
using INAF.Libraries.Net.Sumo;
using INAF.Libraries.Net.Sumo.Models;
using INAF.Libraries.Net.Sumo.RunParams;
using Microsoft.Extensions.DependencyInjection;
using static INAF.Libraries.Net.Log.Values.Enums;

namespace INAF.Apps.Console.SumoApp
{
    internal class Worker
    {
        private readonly IServiceProvider serviceProvider;
        private readonly PhasesCommonItems phasesCommonItems;
        private readonly LogHelper logHelper;

        public Worker(IServiceProvider serviceProvider,
                      PhasesCommonItems phasesCommonItems,
                      LogHelper logHelper)
        {
            this.serviceProvider = serviceProvider;
            this.phasesCommonItems = phasesCommonItems;
            this.logHelper = logHelper;
        }

        public async Task<int> doWorkAsync(RunParams runParams,
                                           INAF.Libraries.Net.Sumo.Models.IOParamsModel ioParamsModel,
                                           int phase,
                                           bool continueWithPhase2)
        {
            if (ioParamsModel == null)
            {
                logHelper.add("Something went wrong with input params in setttings file, please check used values.", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            if (ioParamsModel.InputFilesModel == null)
            {
                logHelper.add("Something went wrong with input files in setttings file, please check used path and names.", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            if (ioParamsModel.OutputFilesModel == null)
            {
                logHelper.add("Something went wrong with output files in setttings file, please check used path and names.", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            switch (phase)
            {
                case 1:
                    if (runParams.Phase1 == null)
                    {
                        logHelper.add("Something went wrong with Phase1: it is null.");
                        return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
                    }
                    return await executePhase1Async(runParams.Phase1, 
                                                    ioParamsModel, 
                                                    continueWithPhase2, 
                                                    runParams.Phase2);

                case 2:
                    if (runParams.Phase2 == null)
                    {
                        logHelper.add("Something went wrong with Phase2: it is null.");
                        return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
                    }

                    /* read input data */
                    int executionCode = await readQubeAsync(ioParamsModel);
                    if (executionCode != INAF.Libraries.Net.Data.Readers.Values.Constants.SUCCESS_CODE)
                    {
                        logHelper.add("Something went wrong during reading input data.");
                        logHelper.setCompleted();
                        return executionCode;
                    }

                    var phase2Manager = serviceProvider.GetRequiredService<Phase2Manager>();
                    bool loadingDatFilesRequired = true; // true when phase 2 is executed alone
                    bool loadingJsonFilesRequired = true;
                    return await executePhase2Async(runParams.Phase2, 
                                                    ioParamsModel,
                                                    loadingDatFilesRequired, 
                                                    loadingJsonFilesRequired);

                default:
                    logHelper.add("Something went wrong with selected phase: value not allowed.");
                    logHelper.setCompleted();
                    return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }
        }

        private async Task<int> executePhase1Async(Phase1Model phase1Model,
                                                   INAF.Libraries.Net.Sumo.Models.IOParamsModel ioParamsModel,
                                                   bool continueWithPhase2,
                                                   Phase2Model? phase2Model = null)
        {
            /* read input data */
            int executionCode = await readQubeAsync(ioParamsModel);
            if (executionCode != INAF.Libraries.Net.Data.Readers.Values.Constants.SUCCESS_CODE)
            {
                logHelper.add("Something went wrong during reading input data.");
                logHelper.setCompleted();
                return executionCode;
            }

            /* create folder for saving results from phase 1 */
            string outputPathPhase1 = Path.Combine(ioParamsModel.OutputFilesModel!.Path, INAF.Libraries.Net.Sumo.Values.Constants.PHASE1);
            if (Directory.Exists(outputPathPhase1))
                Directory.Delete(outputPathPhase1, true);

            Directory.CreateDirectory(outputPathPhase1);

            /* execute phase 1 */
            var phase1Manager = serviceProvider.GetRequiredService<Phase1Manager>();
            executionCode = phase1Manager.execute(phasesCommonItems.ParametersInfo, 
                                                  phase1Model,
                                                  ioParamsModel.OutputFilesModel!.Path, 
                                                  outputPathPhase1);
            if (executionCode != INAF.Libraries.Net.Data.Readers.Values.Constants.SUCCESS_CODE)
            {
                logHelper.add("Something went wrong during Phase1 execution.");
                logHelper.setCompleted();
                return executionCode;
            }

            if (!continueWithPhase2)
            {
                logHelper.setCompleted();
                return INAF.Libraries.Net.Data.Readers.Values.Constants.SUCCESS_CODE;
            }

            if (phase2Model == null)
            {
                logHelper.add("Something went wrong with Phase2: it is null.");
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            /* execute phase 2 */
            return await executePhase2Async(phase2Model, ioParamsModel);
        }

        public async Task<int> executePhase2Async(Phase2Model phase2Model,
                                                  INAF.Libraries.Net.Sumo.Models.IOParamsModel ioParamsModel,
                                                  bool loadingDatFilesRequired = false,
                                                  bool loadingJsonFilesRequired = false)
        {
            /* create folder for saving results from phase 2 */
            string outputPathPhase2 = Path.Combine(ioParamsModel.OutputFilesModel!.Path, "phase2");
            if (Directory.Exists(outputPathPhase2))
                Directory.Delete(outputPathPhase2, recursive: true);
            Directory.CreateDirectory(outputPathPhase2);

            /* execute phase 2 */
            var phase2Manager = serviceProvider.GetRequiredService<Phase2Manager>();
            int executionCode = await phase2Manager.executeAsync(phase2Model,
                                                                 ioParamsModel, 
                                                                 outputPathPhase2, 
                                                                 loadingDatFilesRequired, 
                                                                 loadingJsonFilesRequired);

            logHelper.setCompleted();

            return executionCode;
        }

        private async Task<int> readQubeAsync(INAF.Libraries.Net.Sumo.Models.IOParamsModel ioParamsModel)
        {
            var readersHelper = serviceProvider.GetRequiredService<ReadersHelper>();
            string headerFilepath = Path.Combine(ioParamsModel.InputFilesModel!.FolderPath, ioParamsModel.InputFilesModel.HeaderFilename);
            Qube? qube = await readersHelper.readEnviFileProcedureAsync(headerFilepath,
                                                                        variablesToBeUsed: null,
                                                                        useGuessDatFilepath: true);
            if (qube == null)
            {
                logHelper.add($"Qube is null, something went wrong with reading file: {headerFilepath}", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            var enviHeader = qube.Header as EnviHeader;
            if (enviHeader == null)
            {
                logHelper.add($"ENVI header is null, something went wrong with reading header from qube: {headerFilepath}", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            if (!enviHeader.BandNames.IsAny())
            {
                logHelper.add($"ENVI header does not contain band names, something went wrong with reading header from qube: {headerFilepath}", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            List<ParameterInfoModel> parametersInfo = new List<ParameterInfoModel>();
            int bandsNum = enviHeader.BandNames!.Length;
            for (int i = 1; i < bandsNum + 1; i++)
            {
                var bandAs2DArray = qube.getBandAs2DArray<float>(i);
                if (bandAs2DArray == null || bandAs2DArray.Values == null)
                {
                    logHelper.add($"Band {i} is null, something went wrong with reading data from qube: {headerFilepath}", LogMessageType.Error, LogVerbosity.None);
                    return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
                }

                string histogramName = (enviHeader.BandNames.IsAny() ? enviHeader.BandNames![i - 1] : $"test{i - 1}").Replace(" ", "_");
                parametersInfo.Add(new ParameterInfoModel(i, histogramName, bandAs2DArray.Values));
            }

            /* save parameters for being re-used */
            phasesCommonItems.setParametersInfo(parametersInfo);

            return INAF.Libraries.Net.Data.Readers.Values.Constants.SUCCESS_CODE;
        }
    }
}
