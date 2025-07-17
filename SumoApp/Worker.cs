using INAF.Libraries.Net.ConsoleAppsCommon.Models;
using INAF.Libraries.Net.Data.Qubes;
using INAF.Libraries.Net.Data.Qubes.Header;
using INAF.Libraries.Net.Data.Readers.Helpers;
using INAF.Libraries.Net.Data.Results;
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
        private readonly Calculator calculator;
        private readonly LogHelper logHelper;

        public Worker(IServiceProvider serviceProvider,
                      Calculator sumoCalculator,
                      LogHelper logHelper)
        {
            this.serviceProvider = serviceProvider;
            this.calculator = sumoCalculator;
            this.logHelper = logHelper;
        }

        public async Task<int> doWorkAsync(RunParams runParams,
                                           IOParamsModel ioParamsModel)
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

            switch (runParams.Phase)
            {
                default:
                    if (runParams.Phase1 == null)
                    {
                        logHelper.add("Something went wrong with Phase1: it is null.");
                        return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
                    }
                    return await executePhase1Async(runParams.Phase1, ioParamsModel);
            }
        }

        private async Task<int> executePhase1Async(Phase1Model phase1Model,
                                                   IOParamsModel ioParamsModel)
        {
            var readersHelper = serviceProvider.GetRequiredService<ReadersHelper>();
            string dataFilepath = Path.Combine(ioParamsModel.InputFilesModel!.FolderPath, ioParamsModel.InputFilesModel.DataFilename);
            Qube? qube = await readersHelper.readEnviFileProcedureAsync(dataFilepath,
                                                                        variablesToBeUsed: null,
                                                                        useGuessDatFilepath: true);
            if (qube == null)
            {
                logHelper.add($"Qube is null, something went wrong with reading file: {dataFilepath}", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            var enviHeader = qube.Header as EnviHeader;
            if (enviHeader == null)
            {
                logHelper.add($"ENVI header is null, something went wrong with reading header from qube: {dataFilepath}", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            if (!enviHeader.BandNames.IsAny())
            {
                logHelper.add($"ENVI header does not contain band names, something went wrong with reading header from qube: {dataFilepath}", LogMessageType.Error, LogVerbosity.None);
                return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
            }

            List<ParameterInfoModel> parametersInfo = new List<ParameterInfoModel>();
            int bandsNum = enviHeader.BandNames!.Length;
            for (int i = 1; i < bandsNum + 1; i++)
            {
                var bandAs2DArray = qube.getBandAs2DArray<float>(i);
                if (bandAs2DArray == null || bandAs2DArray.Values == null)
                {
                    logHelper.add($"Band {i} is null, something went wrong with reading data from qube: {dataFilepath}", LogMessageType.Error, LogVerbosity.None);
                    return INAF.Libraries.Net.Data.Readers.Values.Constants.ERROR_CODE;
                }

                string histogramName = (enviHeader.BandNames.IsAny() ? enviHeader.BandNames![i - 1] : $"test{i - 1}");
                parametersInfo.Add(new ParameterInfoModel(histogramName, bandAs2DArray.Values));
            }

            string outputPath = Path.Combine(ioParamsModel.OutputFilesModel!.Path, "phase1");
            if (!Directory.Exists(outputPath))
                Directory.CreateDirectory(outputPath);

            calculator.executePhase1(parametersInfo, phase1Model, outputPath);

            return 0; // Return success code
        }
    }
}
