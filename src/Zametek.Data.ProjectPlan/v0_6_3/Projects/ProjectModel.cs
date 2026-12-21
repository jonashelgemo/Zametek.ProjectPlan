namespace Zametek.Data.ProjectPlan.v0_6_3
{
    [Serializable]
    public record ProjectModel
    {
        public string Version { get; } = Versions.v0_6_3;

        public Guid Id { get; init; }

        public Guid Root { get; init; }

        public Guid Current { get; init; }

        public List<ProjectScenarioNodeModel> Nodes { get; init; } = [];

        // v0.6.3 changes only the nodes, so the scenarios are those of v0.6.2.
        public List<v0_6_2.ProjectScenarioFileModel> Files { get; init; } = [];

        public List<v0_6_0.ProjectScenarioTagModel> Tags { get; init; } = [];

        public v0_6_1.ProjectDisplaySettingsModel DisplaySettings { get; init; } = new();
    }
}
