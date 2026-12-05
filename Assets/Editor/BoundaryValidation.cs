namespace DeerWolfSim.Editor
{
    // Legacy entry points now exercise mainSave's wall system, never animal clamping.
    public static class BoundaryValidation
    {
        public static void Run() => MainSaveIntegrationValidation.Run();
        public static void RunSample() => MainSaveIntegrationValidation.RunSample();
    }
}
