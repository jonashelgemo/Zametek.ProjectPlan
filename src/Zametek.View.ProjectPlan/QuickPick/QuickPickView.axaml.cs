using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Zametek.View.ProjectPlan
{
    public partial class QuickPickView
        : UserControl
    {
        private const int c_PageStep = 8;

        private IReadOnlyList<QuickPickItem> m_Items = [];
        private List<QuickPickItem> m_Shown = [];
        private bool m_StayOpen;
        private IInputElement? m_ReturnFocus;
        private Action<string>? m_AcceptText;

        public QuickPickView()
        {
            InitializeComponent();
            Query.AddHandler(KeyDownEvent, Query_KeyDown, RoutingStrategies.Tunnel);
            Query.TextChanged += (_, _) => Filter();
            Results.Tapped += (_, _) => AcceptSelected();
            Backdrop.PointerPressed += (_, _) => Close();
        }

        public bool IsOpen => IsVisible;

        /// <summary>
        /// Shows the items. A choice closes the box, unless stayOpen is set: then the box stays for more choices, as
        /// the dependency picker does.
        /// </summary>
        public void Open(string heading, string watermark, string hint, IReadOnlyList<QuickPickItem> items, bool stayOpen)
        {
            ArgumentNullException.ThrowIfNull(items);
            m_ReturnFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            m_Items = items;
            m_StayOpen = stayOpen;
            m_AcceptText = null;
            Results.IsVisible = true;
            Heading.Text = heading;
            Heading.IsVisible = !string.IsNullOrEmpty(heading);
            Query.PlaceholderText = watermark;
            Hint.Text = hint;
            Query.Text = string.Empty;
            Filter();
            IsVisible = true;
            Dispatcher.UIThread.Post(() => Query.Focus(), DispatcherPriority.Input);
        }

        /// <summary>
        /// Asks for a text, such as a name: Enter gives the text to accept and closes the box.
        /// </summary>
        public void OpenInput(string heading, string watermark, string hint, string text, Action<string> accept)
        {
            ArgumentNullException.ThrowIfNull(accept);
            Open(heading, watermark, hint, [], stayOpen: false);
            m_AcceptText = accept;
            Results.IsVisible = false;
            Query.Text = text;
            Dispatcher.UIThread.Post(() => Query.SelectAll(), DispatcherPriority.Input);
        }

        public void Close()
        {
            if (!IsVisible)
            {
                return;
            }
            IsVisible = false;
            m_Items = [];
            m_Shown = [];
            m_AcceptText = null;
            Results.ItemsSource = null;
            m_ReturnFocus?.Focus();
        }

        private void Filter()
        {
            string query = Query.Text ?? string.Empty;
            m_Shown =
            [
                .. m_Items
                    .Select((item, index) => (item, index, score: FuzzyMatch.Score(query, $@"{item.Title} {item.Detail}")))
                    .Where(x => x.score is not null)
                    .OrderByDescending(x => x.score)
                    .ThenBy(x => x.index)
                    .Select(x => x.item),
            ];
            Results.ItemsSource = m_Shown;
            Results.SelectedIndex = m_Shown.Count > 0 ? 0 : -1;
        }

        private void Move(int step)
        {
            if (m_Shown.Count == 0)
            {
                return;
            }
            int index = Math.Clamp(Results.SelectedIndex + step, 0, m_Shown.Count - 1);
            Results.SelectedIndex = index;
            Results.ScrollIntoView(index);
        }

        private void AcceptSelected()
        {
            if (m_AcceptText is Action<string> acceptText)
            {
                string text = (Query.Text ?? string.Empty).Trim();
                if (text.Length > 0)
                {
                    Close();
                    acceptText(text);
                }
                return;
            }
            if (Results.SelectedItem is not QuickPickItem item)
            {
                return;
            }
            if (!m_StayOpen)
            {
                Close();
            }
            item.Accept(item);
            if (m_StayOpen)
            {
                Query.SelectAll();
                Query.Focus();
            }
        }

        private void Query_KeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Down:
                    Move(1);
                    break;
                case Key.Up:
                    Move(-1);
                    break;
                case Key.PageDown:
                    Move(c_PageStep);
                    break;
                case Key.PageUp:
                    Move(-c_PageStep);
                    break;
                case Key.Enter:
                    AcceptSelected();
                    break;
                case Key.Escape:
                    Close();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }
    }
}
