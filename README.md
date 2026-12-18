# AutoTIA

Modular solution for engineering automation, semantic Ladder/FBD decoding, and online PLC monitoring/diagnostics on **Siemens TIA Portal (V17–V21)**.

## `src/` Structure

```text
src/
├── TiaMcpServer/                  # [Windows, C# .NET 4.8] Openness core + WinCC + Watch/Force + S7/OPC UA
├── OfflineReader/                 # [Windows, C# .NET 10] Offline .apXX/.zapXX reader
├── plctap/                        # [Linux/Windows, Python] Online runtime: S7comm/S7CommPlus (s7plus) + OPC UA + Modbus/FINS/MELSEC
└── simaticml_decoder/             # [Linux/Windows, Python] Offline SimaticML LAD/FBD -> SCL + JSON decoder
```

*(Root contains [pyproject.toml](pyproject.toml), [tia.cmd](tia.cmd), and `scripts/`. See [LICENSE.txt](LICENSE.txt) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for licensing terms.)*

> [!WARNING]
> **Industrial Safety Notice:** Connecting to, downloading to, or writing values to PLCs and industrial runtimes in online/production environments carries **physical, operational, and process safety risks**. Never use these tools in production without thorough offline validation, testing, and appropriate physical and software safeguards.

> [!NOTE]
> **Trademark & Non-Affiliation Disclaimer:** AutoTIA is an independent open-source project and is **not affiliated with, endorsed by, or sponsored by Siemens AG**. This repository contains **no Siemens source code, proprietary DLLs, or confidential documentation**; all TIA Portal Openness dependencies are resolved locally from official user-installed prerequisites. "Siemens" and "TIA Portal" are registered trademarks of Siemens AG, used strictly to identify compatibility.

## Build & Usage

### 1. Python Tooling (Linux / Windows)
**Prerequisites:** Python `>= 3.11` and [`uv`](https://docs.astral.sh/uv/) (or `pip`).

- **Install dependencies:**
  ```bash
  uv sync
  ```
- **LAD/FBD Decoder (`simaticml_decoder`):**
  ```bash
  uv run simaticml-decode path/to/block.xml --format both
  # or without uv:
  PYTHONPATH=src python3 -m simaticml_decoder.cli path/to/block.xml --format both
  ```
- **Online PLC Runtime (`plctap`):**
  ```bash
  uv run plctap
  ```

### 2. Windows PC/VM with TIA Portal (V17–V21)
**Prerequisites:**
- **TIA Portal** (V17, V18, V19, V20, or V21) with **TIA Portal Openness** installed.
- Your Windows user added to the local `Siemens TIA Openness` group.
- **.NET SDK** (`.NET 10 SDK` recommended — builds both `OfflineReader` on `net10.0` and `TiaMcpServer` on `net48` via `Microsoft.NETFramework.ReferenceAssemblies.net48` NuGet).

**Build:**
1. Build only the TIA Portal version(s) installed on your machine (or omit `-Versions` to build all `17..21`):
   ```powershell
   .\scripts\build-all.ps1 -Versions 17,19   # or 20,21, etc.
   ```
   This compiles `TiaMcpServer` (`Release`, `x64`), publishes `OfflineReader` (`win-x64`, self-contained), and places the binaries into `runtime\v<version>\`.
2. *(Optional)* Custom SimaticML XSD schemas path (for `ValidateSimaticMlXml`):
   By default, schemas are auto-detected from `C:\Program Files\Siemens\Automation\Portal V<xx>\PublicAPI\<Vxx>\Schemas` or a local `Schemas\` folder. If TIA Portal is installed in a custom path, pass `-SchemasDir` at build time or set `AUTOTIA_SCHEMAS_DIR` at runtime:
   ```powershell
   .\scripts\build-all.ps1 -Versions 21 -SchemasDir "D:\Siemens\Portal V21\PublicAPI\V21\Schemas"
   # or via dotnet build:
   dotnet build src\TiaMcpServer\TiaMcpServer.csproj -c Release -p:SimaticMlSchemasDir="D:\Siemens\Portal V21\PublicAPI\V21\Schemas"
   ```
3. *(Optional)* Manual build for a single version (e.g., V21):
   ```powershell
   dotnet build src\TiaMcpServer\TiaMcpServer.csproj -c Release
   dotnet publish src\OfflineReader\TiaMcp.OfflineReader.csproj -c Release -r win-x64 --self-contained true
   ```
4. Validate the TIA Portal environment:
   ```cmd
   tia.cmd --doctor
   ```
5. Configure your MCP client using [mcp.json.example](mcp.json.example).

---

## MCP Tools Reference

### 1. `TiaMcpServer` (428 tools — Windows / TIA Portal Openness V17–V21)

<details>
<summary><strong>Connection, Session, Settings, Diagnostics, Guides & Meta</strong> (20 tools)</summary>

`Bootstrap`, `CallTool`, `Connect`, `ConnectIsolated`, `Disconnect`, `Doctor`, `EnsureOpennessUserGroup`, `FindTools`, `GetAuthoringGuide`, `GetPgPcDiagnostic`, `GetState`, `GetTeamcenterStatus`, `GetTiaErrorReport`, `GetTiaPortalSettings`, `ListTiaErrorReports`, `OpenInTiaEditor`, `SetTiaPortalSettings`, `TiaBatch`, `TiaJob`, `ValidateAutomationContext`

</details>

<details>
<summary><strong>Projects, Languages, Texts, Graphics, Archives & Multiuser</strong> (36 tools)</summary>

`ArchiveProject`, `AttachToOpenProject`, `CloseProject`, `CreateMultiuserLocalSession`, `CreateProject`, `CreateProjectUser`, `DeleteMultiuserLocalSession`, `ExportProjectTexts`, `GetMultiuserLockStatus`, `GetMultiuserSessionInfo`, `GetProject`, `GetProjectHistory`, `GetProjectLanguages`, `GetProjectTopology`, `GetProjectTree`, `ImportProjectTexts`, `ListGlobalUmcUsers`, `ListMultiuserServers`, `ListPortalProcessProjects`, `ListProjectGraphics`, `ListProjectUsers`, `ManageProjectGraphic`, `OpenMultiuserLocalSession`, `OpenProject`, `OpenProjectAsReadOnly`, `OpenProjectWithCredentials`, `ProbeOfflineProject`, `ProtectProjectWithAdmin`, `RemoveProjectUser`, `RetrieveProjectArchive`, `SaveAsProject`, `SaveProject`, `ScaffoldProject`, `SeedProjectFromReference`, `SetProjectLanguages`, `UnprotectProject`

</details>

<details>
<summary><strong>Hardware, Devices, Drives, Network & CAx/AML</strong> (45 tools)</summary>

`AddDevice`, `AddDeviceWithFallback`, `AddGsdDeviceWithProbe`, `AddHardwareCatalogDeviceWithProbe`, `AttachDeviceNodeToSubnet`, `ChangeCpuType`, `CompileHardware`, `ConfigureDeviceChannel`, `ConnectDeviceNodesToProfinetSubnet`, `ConnectPortInterconnection`, `DeleteDevice`, `DumpDeviceAttributes`, `EnsureSubnet`, `ExportDeviceAml`, `GetDeviceInfo`, `GetDeviceIpAddress`, `GetDeviceItemInfo`, `GetDeviceItemIoAddresses`, `GetDeviceItemNetworkInfo`, `GetDeviceItemTree`, `GetDevicePlugLocations`, `GetDevices`, `GetDriveAdvancedInfo`, `GetDriveParameters`, `GetDriveTelegrams`, `ImportDeviceConfigurationAml`, `ListDccCharts`, `ListDriveDevices`, `ListRhSystems`, `ListSinumerikInfo`, `ListTransferAreas`, `ManageIoSystem`, `MoveCopyDeviceItem`, `PlanHardwareNetworkConfiguration`, `PlugDeviceItem`, `ProbeHardwareHmiConnectionOwnerCandidates`, `ProbeHardwareHmiConnectionWhitelistedServices`, `ReconcileEplanAml`, `SaveDriveRamToRom`, `SearchHardwareCatalog`, `SearchInstalledGsdDevices`, `SetCpuCommonSettings`, `SetDeviceItemAttribute`, `SetDeviceItemIoAddress`, `SetDriveParameter`

</details>

<details>
<summary><strong>PLC Blocks, Types, Sources, Snapshots, Units, ProDiag & SimaticML Builders</strong> (81 tools)</summary>

`AssignProDiagFb`, `AuditPlcAddressConflicts`, `BuildFlgNetCallXml`, `BuildFlgNetRungXml`, `BuildPlcGlobalDbXml`, `BuildPlcSymbolManifestFromXmlPath`, `BuildPlcTagTableXml`, `BuildPlcUdtXml`, `BuildStructuredTextXml`, `CompileAndDiagnosePlc`, `CompileSoftware`, `ComposePlcFbBlockXml`, `ComposePlcFbdRungBlockXml`, `ComposePlcFcBlockXml`, `ComposePlcLadFcBlockXml`, `ComposePlcLadRungBlockXml`, `CreateInstanceDB`, `CreateObjectSnapshot`, `CreatePlcBlockGroup`, `CreatePlcUdtFolder`, `CreateProDiagFb`, `CreateSoftwareUnit`, `DeletePlcBlock`, `DeletePlcExternalSource`, `DeletePlcType`, `DeletePlcUdtFolder`, `DeleteSoftwareUnit`, `DescribeBlockLogic`, `ExportAsDocuments`, `ExportBlock`, `ExportBlocks`, `ExportBlocksAsDocuments`, `ExportDbSnapshot`, `ExportProDiagInfo`, `ExportProDiagSupervisions`, `ExportType`, `ExportTypes`, `GenerateAcceptanceReport`, `GenerateBlocksFromExternalSource`, `GenerateErrorReport`, `GenerateIndustrialPattern`, `GenerateSourceFromBlock`, `GetBlockFingerprint`, `GetBlockInfo`, `GetBlockProtectionStatus`, `GetBlocks`, `GetBlocksWithHierarchy`, `GetCrossReferences`, `GetDbMemberStartValue`, `GetPlcExternalSources`, `GetSoftwareInfo`, `GetSoftwareTree`, `GetSoftwareUnits`, `GetTypeInfo`, `GetTypes`, `GetUnitRelations`, `ImportBlock`, `ImportBlocksFromDirectory`, `ImportBlocksFromDocuments`, `ImportFromDocuments`, `ImportPlcExternalSource`, `ImportPlcProgramFromDirectory`, `ImportProDiagSupervisions`, `ImportType`, `ListObjectSnapshots`, `ListPlcBlocksPaged`, `ManagePlcDataBlockSnapshot`, `ManageUnitRelation`, `MoveBlockToGroup`, `PlcBuildAndImport`, `ProtectPlcBlock`, `PublishSoftwareUnitObject`, `RenamePlcObject`, `RenamePlcUdt`, `RepairAndReimportBlock`, `RestoreObjectSnapshot`, `SetDbMemberStartValue`, `SetObPriorityNumber`, `UnprotectPlcBlock`, `ValidateSimaticMlXml`, `WritePlcSclSourceFile`

</details>

<details>
<summary><strong>Tags, Constants, Watch/Force Tables & Technology Objects</strong> (44 tools)</summary>

`AddPlcWatchTableEntries`, `ClearPlcWatchTableEntries`, `CompileTechnologyObject`, `CreatePlcTagTable`, `CreatePlcTagTableFolder`, `CreatePlcWatchTable`, `CreateTechnologyObject`, `CreateWatchForceTableFolder`, `DeletePlcTag`, `DeletePlcTagTable`, `DeletePlcTagTableFolder`, `DeletePlcUserConstant`, `DeletePlcWatchTable`, `DeleteTechnologyObject`, `DeleteWatchForceTableFolder`, `ExportPlcTagTable`, `ExportPlcTagTableCsv`, `ExportPlcWatchTable`, `ExportPlcWatchTablesToDirectory`, `ExportTechnologyObject`, `ExportTechnologyObjectsToDirectory`, `GetPlcForceTableEntries`, `GetPlcForceTables`, `GetPlcTagTables`, `GetPlcTags`, `GetPlcWatchTableEntries`, `GetPlcWatchTables`, `GetTechnologyObjectParameters`, `GetTechnologyObjects`, `ImportPlcTagTable`, `ImportPlcTagTableCsv`, `ImportPlcTagTablesFromDirectory`, `ImportTechnologyObject`, `ImportTechnologyObjectsFromDirectory`, `ListWatchAndForceTables`, `RemovePlcWatchTableEntries`, `RenamePlcTag`, `RenamePlcTagTable`, `SetPlcTag`, `SetTechnologyObjectParameter`, `SetWatchTableModifyValue`, `UpdatePlcTag`, `UpsertPlcTag`, `UpsertPlcUserConstant`

</details>

<details>
<summary><strong>HMI (Classic & WinCC Unified) & Alarms</strong> (64 tools)</summary>

`AnalyzeHmiTemplateReference`, `AnalyzeUnifiedHmiTemplateLayout`, `ApplyUnifiedHmiLayout`, `ApplyUnifiedHmiScreenDesignJson`, `ApplyUnifiedHmiTheme`, `BindUnifiedHmiButtonPressedTag`, `BindUnifiedHmiTagDynamization`, `BuildClassicHmiMinimalPackage`, `BuildClassicHmiScreenXml`, `BuildClassicHmiTagTableXml`, `BuildUnifiedHmiButtonActionScript`, `BuildUnifiedHmiLayoutDesignJson`, `BuildUnifiedHmiTemplateApplyDesignJson`, `BuildUnifiedHmiTemplateApplyDesignManifest`, `BuildUnifiedHmiThemeDesignJson`, `CompileAndDiagnoseHmi`, `DescribeHmiScreen`, `DescribeHmiScreenItem`, `DescribeHmiSoftware`, `DescribeHmiTag`, `DescribeHmiTagTable`, `DescribeUnifiedHmiButtonEventScript`, `EnsureStartStopUnifiedHmi`, `EnsureUnifiedHmiAnalogAlarm`, `EnsureUnifiedHmiButtonAction`, `EnsureUnifiedHmiButtonEventHandler`, `EnsureUnifiedHmiConnection`, `EnsureUnifiedHmiDiscreteAlarm`, `EnsureUnifiedHmiDynamization`, `EnsureUnifiedHmiLog`, `EnsureUnifiedHmiScreen`, `EnsureUnifiedHmiScreenItem`, `EnsureUnifiedHmiTag`, `EnsureUnifiedHmiTagTable`, `ExportAlarmClasses`, `ExportAlarmInstanceTexts`, `ExportAlarmTextLists`, `ExportHmiClassicResource`, `ExportHmiConnection`, `ExportHmiProgram`, `ExportHmiScreen`, `ExportHmiTagTable`, `GetHmiConnections`, `GetHmiProgramInfo`, `GetHmiScreenItemDetails`, `GetHmiScreens`, `GetHmiScriptContent`, `GetHmiTagDetails`, `GetHmiTagTables`, `GetHmiTags`, `GetUnifiedHmiDiscreteAlarms`, `ImportAlarmClasses`, `ImportAlarmTextLists`, `ImportHmiConnection`, `ImportHmiScreen`, `ImportHmiScreensFromDirectory`, `ImportHmiTagTable`, `ImportHmiTagTablesFromDirectory`, `ListHmiClassicResources`, `ListHmiUnifiedResources`, `ListUnifiedHmiApiTypes`, `ModifyHmiScript`, `SetUnifiedHmiButtonEventScriptCode`, `WriteClassicHmiMinimalPackageFiles`

</details>

<details>
<summary><strong>Online, Download, Upload, Monitoring, OPC UA, S7/S7Plus & Causal Trace</strong> (45 tools)</summary>

`BrowseOpcUaNodes`, `BrowsePlcSymbolsS7Plus`, `CheckDownloadReadiness`, `ComparePlcHardware`, `CompareSoftwareToOnline`, `CreatePlcAlarmSubscriptionS7Plus`, `CreatePlcSubscriptionS7Plus`, `DeletePlcAlarmSubscriptionS7Plus`, `DeletePlcSubscriptionS7Plus`, `DownloadPlcToMemoryCard`, `DownloadToPlc`, `ExportOpcUaInterface`, `GetOnlineState`, `GetOpcUaConfig`, `GetPlcAlarmsS7Plus`, `GetPlcBlockPropertiesS7Plus`, `GetPlcRunStateS7`, `GetPlcStateAndProtectionS7Plus`, `GetPutGetAccess`, `GoOffline`, `GoOfflineAll`, `GoOnline`, `ImportOpcUaInterface`, `ListPlcDatablocksS7Plus`, `MonitorWatchTableLiveS7`, `PlanOnlineReadOnlyDataProvider`, `PlanOnlineReadOnlyMonitoring`, `PollPlcAlarmSubscriptionS7Plus`, `PollPlcSubscriptionS7Plus`, `ProbePlcMonitorOnlineCapabilities`, `ProbeS7CpuIdentity`, `ReadPlcAreaS7Plus`, `ReadPlcLiveValuesOpcUa`, `ReadPlcLiveValuesS7`, `ReadPlcSymbolsS7Plus`, `ReadPlcWatchTableCurrentValuesReadOnly`, `SamplePlcLiveValuesS7`, `ScanOnlineAccess`, `SetOpcUaInterfaceEnabled`, `SetPlcOperatingStateS7Plus`, `SetPutGetAccess`, `TraceTagCause`, `TraceTagCauseLive`, `UploadStationFromPlc`, `WritePlcSymbolsS7Plus`

</details>

<details>
<summary><strong>PLCSIM Simulation</strong> (25 tools)</summary>

`PlcSimArchive`, `PlcSimCreate`, `PlcSimCreateVirtualInterface`, `PlcSimDelete`, `PlcSimDeletePersistence`, `PlcSimGetInstanceConfig`, `PlcSimGetInstanceDiagnostics`, `PlcSimGetNetworkMode`, `PlcSimInfo`, `PlcSimList`, `PlcSimListPersistence`, `PlcSimListTags`, `PlcSimMemoryReset`, `PlcSimPowerOff`, `PlcSimPowerOn`, `PlcSimReadTag`, `PlcSimReadTags`, `PlcSimRetrieve`, `PlcSimRun`, `PlcSimSetInstanceConfig`, `PlcSimSetIp`, `PlcSimSetNetworkMode`, `PlcSimStop`, `PlcSimWriteTag`, `PlcSimWriteTags`

</details>

<details>
<summary><strong>Libraries, VCI, Safety, Security, TestSuite & Optional Packages</strong> (44 tools)</summary>

`AnalyzeGlobalLibraryPackage`, `AssignUmacRoleToUser`, `CheckLibraryUpdates`, `CleanUpProjectLibrary`, `CloseGlobalLibrary`, `ConnectProjectToWorkspace`, `CreateGlobalLibrary`, `CreateSafetyRuntimeGroup`, `CreateSafetyUnit`, `CreateUmacRole`, `CreateVersionControlWorkspace`, `DeleteSafetyRuntimeGroup`, `ExportCfcChartXml`, `GetSafetySettings`, `GetSafetySignatures`, `GetSafetyStatus`, `GetVersionControlStatus`, `GetVersionControlWorkspaces`, `HarmonizeProjectLibrary`, `ImportMasterCopyFromGlobalLibrary`, `ListGlobalLibraries`, `ListOptionalCharts`, `ListPlcCertificates`, `ListProjectLibraryTypes`, `ListSafetyRuntimeGroups`, `ListSafetyUnits`, `ListSivarcRules`, `ListUmacRoles`, `LoginSafetyOfflineProgram`, `LogoffSafetyOfflineProgram`, `ManageDeviceUsers`, `OpenGlobalLibrary`, `PlanGlobalLibraryTemplateReuse`, `PrintSafetySummary`, `ProbeGlobalLibrary`, `RunApplicationTest`, `RunSivarcGeneration`, `RunStyleGuideCheck`, `RunSystemTest`, `SaveGlobalLibrary`, `SetPlcAccessLevel`, `SetPlcMasterSecret`, `SyncVersionControlWorkspace`, `UpdateProjectLibraryInstances`

</details>

<details>
<summary><strong>Low-Level Reflection, Exports & Validation Suites</strong> (26 tools)</summary>

`ClearExports`, `DeleteExport`, `DescribeObject`, `DescribeObjectProperty`, `DescribeService`, `GetExport`, `GetObjectProperty`, `InvokeObject`, `InvokeService`, `ListExports`, `ListObjectChildren`, `SaveExport`, `BuildReleaseDiagnosticReport`, `BuildReleaseManifest`, `BuildReleaseRunbook`, `RebuildReleaseHandoffArtifacts`, `RunCapabilitySelfTest`, `RunClassicHmiOfflineValidationSuite`, `RunClassicHmiTemporaryImportPreflight`, `RunHmiActionScriptRecipeSafetySelfTest`, `RunHmiTemplatePlcSyncPrecheckSuite`, `RunOfflineReleaseValidationSuite`, `RunOnlineMonitoringSafetySelfTest`, `RunV2PlanCompletionAudit`, `ValidateClassicHmiMinimalPackageFiles`, `ValidateClassicHmiMinimalPackagePlcSync`

</details>

### 2. `plctap` (17 tools — Linux / Windows Online PLC Runtime)

<details>
<summary><strong>Online Protocol, Diagnostics, PCAP & Proxy Tools</strong> (17 tools)</summary>

`probe_device`, `detect_device`, `plc_read`, `plc_write`, `plc_browse`, `plc_run_fat_sat`, `diagnose`, `parse_frame`, `validate_frame`, `parse_pcap`, `send_frame`, `start_listener`, `stop_listener`, `get_listener_frames`, `start_proxy`, `stop_proxy`, `get_proxy_frames`

</details>

### 3. `simaticml_decoder` (3 tools — Linux / Windows Offline XML Decoder)

<details>
<summary><strong>SimaticML Decoding & Audit Tools</strong> (3 tools)</summary>

`decode_simaticml_block`, `index_simaticml_export`, `audit_address_conflicts`

</details>
