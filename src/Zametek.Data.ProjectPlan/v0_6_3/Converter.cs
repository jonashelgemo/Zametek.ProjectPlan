namespace Zametek.Data.ProjectPlan.v0_6_3
{
    public static class Converter
    {
        // The switch that lets agents change a scenario is new in v0.6.3, and an upgraded node has it off: only the
        // user turns it on.
        public static ProjectModel Upgrade(
            VersionMapper mapper,
            v0_6_2.ProjectModel project)
        {
            ArgumentNullException.ThrowIfNull(mapper);
            ArgumentNullException.ThrowIfNull(project);

            return new ProjectModel
            {
                Id = project.Id,
                Root = project.Root,
                Current = project.Current,
                Nodes = [.. project.Nodes.Select(mapper.FromV0_6_0ToV0_6_3)],
                // The scenarios did not change. The model that was read is not used again, and so they are shared.
                Files = [.. project.Files],
                Tags = [.. project.Tags],
                // A flat record of scalars, so sharing it shares no collection.
                DisplaySettings = project.DisplaySettings,
            };
        }
    }
}
