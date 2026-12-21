using Avalonia.Controls;
using System;
using Zametek.Contract.ProjectPlan;

namespace Zametek.View.ProjectPlan
{
    public partial class WorkspacePageView
        : UserControl
    {
        private const double c_SideWidth = 340.0;

        public WorkspacePageView()
        {
            InitializeComponent();
        }

        // A page with a tool at its side gives it a column that the splitter can resize; a page without one
        // gives all of the width to its tool.
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            bool hasSide = DataContext is IWorkspacePageViewModel { HasSide: true };
            PageGrid.ColumnDefinitions[0].Width = new GridLength(hasSide ? c_SideWidth : 0.0);
            PageGrid.ColumnDefinitions[1].Width = new GridLength(hasSide ? 7.0 : 0.0);
        }
    }
}
