using System.Runtime.CompilerServices;
using ThuVienDAU.Catalog;
using ThuVienDAU.Circulation.LT03;
using ThuVienDAU.Circulation.PH01;
using ThuVienDAU.Circulation.VP01;
using ThuVienDAU.Circulation.VP02;
using ThuVienDAU.Circulation.VP03;
using ThuVienDAU.Forms;

namespace ThuVienDAU.Presentation;

internal static class UiGridSelection
{
    private sealed class GridState
    {
        public bool HasExplicitSelection;
        public bool IsClearing;
        public bool ClearQueued;
    }

    private sealed class TreeState
    {
        public bool HasExplicitSelection;
        public bool SuppressFocusAutoSelect;
        public bool IsClearing;
        public Action? ClearCallback;
        public Func<Control, bool>? PreserveCheck;
    }

    private sealed class OutsideClickFilter : IMessageFilter
    {
        private const int WmLButtonDown = 0x0201, WmRButtonDown = 0x0204;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is not (WmLButtonDown or WmRButtonDown)) return false;
            var clicked = Control.FromHandle(m.HWnd);
            if (clicked is null || IsPopupControl(clicked)) return false;

            var clickedTop = clicked.TopLevelControl;
            var cursor = Cursor.Position;

            List<DataGridView> gridSnapshot;
            List<TreeView> treeSnapshot;
            lock (TrackedLock)
            {
                Tracked.RemoveAll(wr => !wr.TryGetTarget(out var g) || g.IsDisposed);
                gridSnapshot = Tracked.Select(wr => wr.TryGetTarget(out var g) ? g : null).Where(g => g is not null).ToList()!;
                TrackedTrees.RemoveAll(wr => !wr.TryGetTarget(out var t) || t.IsDisposed);
                treeSnapshot = TrackedTrees.Select(wr => wr.TryGetTarget(out var t) ? t : null).Where(t => t is not null).ToList()!;
            }

            foreach (var grid in gridSnapshot)
            {
                if (grid.IsDisposed || !grid.Visible || !grid.IsHandleCreated) continue;
                if (grid.SelectedRows.Count == 0 && grid.CurrentCell is null) continue;
                if (clickedTop is not null && !ReferenceEquals(grid.TopLevelControl, clickedTop)) continue;

                if (ReferenceEquals(clicked, grid) || grid.Contains(clicked))
                {
                    var pt = grid.PointToClient(cursor);
                    var hit = grid.HitTest(pt.X, pt.Y);
                    if (hit.RowIndex < 0 && hit.Type is not (DataGridViewHitTestType.HorizontalScrollBar or DataGridViewHitTestType.VerticalScrollBar))
                        Clear(grid);
                    continue;
                }

                if (ShouldPreserveSelection(grid, clicked)) continue;
                Clear(grid);
            }

            foreach (var tree in treeSnapshot)
            {
                if (tree.IsDisposed || !tree.Visible || !tree.IsHandleCreated) continue;
                if (tree.SelectedNode is null) continue;
                if (clickedTop is not null && !ReferenceEquals(tree.TopLevelControl, clickedTop)) continue;

                if (ReferenceEquals(clicked, tree) || tree.Contains(clicked))
                {
                    var pt = tree.PointToClient(cursor);
                    if (tree.HitTest(pt).Node is null)
                        ClearTree(tree);
                    continue;
                }

                if (clicked is Button) continue;
                if (TreeStates.TryGetValue(tree, out var tState) && tState.PreserveCheck?.Invoke(clicked) == true) continue;
                ClearTree(tree);
            }

            return false;
        }
    }

    private static readonly ConditionalWeakTable<DataGridView, GridState> States = new();
    private static readonly ConditionalWeakTable<TreeView, TreeState> TreeStates = new();
    private static readonly object TrackedLock = new();
    private static readonly List<WeakReference<DataGridView>> Tracked = [];
    private static readonly List<WeakReference<TreeView>> TrackedTrees = [];
    private static bool filterInstalled;

    public static void Attach(DataGridView grid)
    {
        if (grid.FindForm() is MarcForm) return;
        if (!grid.ReadOnly && !grid.Columns.OfType<DataGridViewCheckBoxColumn>().Any()) return;
        if (States.TryGetValue(grid, out _)) return;

        var state = new GridState();
        States.Add(grid, state);

        lock (TrackedLock)
        {
            Tracked.Add(new WeakReference<DataGridView>(grid));
            if (!filterInstalled)
            {
                Application.AddMessageFilter(new OutsideClickFilter());
                filterInstalled = true;
            }
        }

        grid.DataBindingComplete += (_, _) =>
        {
            state.HasExplicitSelection = false;
            grid.ClearSelection();
            QueueDeferredClear(grid, state);
        };
        grid.RowsAdded += (_, e) =>
        {
            if (grid.DataSource is null && e.RowIndex == 0 && !state.HasExplicitSelection)
                QueueDeferredClear(grid, state);
        };
        grid.HandleCreated += (_, _) =>
        {
            if (!state.HasExplicitSelection) QueueDeferredClear(grid, state);
        };
        grid.VisibleChanged += (_, _) =>
        {
            if (grid.Visible && !state.HasExplicitSelection)
            {
                grid.ClearSelection();
                QueueDeferredClear(grid, state);
            }
        };
        grid.MouseDown += (_, e) =>
        {
            var hit = grid.HitTest(e.X, e.Y);
            if (hit.RowIndex >= 0) state.HasExplicitSelection = true;
            else if (hit.Type is not (DataGridViewHitTestType.HorizontalScrollBar or DataGridViewHitTestType.VerticalScrollBar))
                Clear(grid);
        };
        grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.Space)
                state.HasExplicitSelection = true;
        };
        grid.Disposed += (_, _) =>
        {
            lock (TrackedLock)
            {
                Tracked.RemoveAll(wr => !wr.TryGetTarget(out var g) || g.IsDisposed || ReferenceEquals(g, grid));
            }
        };
    }

    public static void MarkExplicit(DataGridView grid)
    {
        if (States.TryGetValue(grid, out var state)) state.HasExplicitSelection = true;
    }

    public static void Clear(DataGridView grid)
    {
        if (grid.IsDisposed || !grid.Visible || !grid.Enabled) return;
        var state = States.TryGetValue(grid, out var s) ? s : null;
        if (state is { IsClearing: true }) return;
        if (state is not null)
        {
            state.IsClearing = true;
            state.HasExplicitSelection = false;
        }
        try
        {
            grid.ClearSelection();
            if (grid.CurrentCell is not null) grid.CurrentCell = null;
        }
        catch (InvalidOperationException) when (state is not null && grid.IsHandleCreated && !grid.IsDisposed)
        {
            QueueDeferredClear(grid, state);
        }
        finally
        {
            if (state is not null) state.IsClearing = false;
        }
    }

    public static void AttachTree(TreeView tree, Action clearCallback, Func<Control, bool>? preserveOnOutsideClick = null)
    {
        if (TreeStates.TryGetValue(tree, out _)) return;
        var state = new TreeState { ClearCallback = clearCallback, PreserveCheck = preserveOnOutsideClick };
        TreeStates.Add(tree, state);

        lock (TrackedLock)
        {
            TrackedTrees.Add(new WeakReference<TreeView>(tree));
            if (!filterInstalled)
            {
                Application.AddMessageFilter(new OutsideClickFilter());
                filterInstalled = true;
            }
        }

        tree.MouseDown += (_, e) =>
        {
            if (tree.HitTest(e.Location).Node is not null) state.HasExplicitSelection = true;
            else ClearTree(tree);
        };
        tree.KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End)
                state.HasExplicitSelection = true;
        };
        tree.BeforeSelect += (_, e) =>
        {
            if (state.IsClearing) return;
            if (e.Action == TreeViewAction.Unknown && state.SuppressFocusAutoSelect) e.Cancel = true;
        };
        tree.AfterSelect += (_, e) =>
        {
            if (!state.IsClearing && e.Node is not null) state.HasExplicitSelection = true;
        };
        tree.Enter += (_, _) => SuppressFocusSelection(tree, state);
        tree.HandleCreated += (_, _) => SuppressFocusSelection(tree, state);
        tree.VisibleChanged += (_, _) => { if (tree.Visible) SuppressFocusSelection(tree, state); };
        tree.Disposed += (_, _) =>
        {
            lock (TrackedLock)
            {
                TrackedTrees.RemoveAll(wr => !wr.TryGetTarget(out var t) || t.IsDisposed || ReferenceEquals(t, tree));
            }
        };
    }

    public static void ResetTreeSelection(TreeView tree)
    {
        if (!TreeStates.TryGetValue(tree, out var state)) return;
        state.HasExplicitSelection = false;
        state.IsClearing = true;
        try { tree.SelectedNode = null; }
        finally { state.IsClearing = false; }
    }

    public static void ClearTree(TreeView tree)
    {
        if (tree.IsDisposed) return;
        var state = TreeStates.TryGetValue(tree, out var s) ? s : null;
        if (state is { IsClearing: true }) return;
        if (state is not null)
        {
            state.IsClearing = true;
            state.HasExplicitSelection = false;
        }
        try { tree.SelectedNode = null; }
        finally { if (state is not null) state.IsClearing = false; }
        state?.ClearCallback?.Invoke();
    }

    private static void SuppressFocusSelection(TreeView tree, TreeState state)
    {
        if (state.HasExplicitSelection || tree.IsDisposed) return;
        state.SuppressFocusAutoSelect = true;
        if (!tree.IsHandleCreated) return;
        tree.BeginInvoke(() =>
        {
            state.SuppressFocusAutoSelect = false;
            if (!tree.IsDisposed && !state.HasExplicitSelection && tree.SelectedNode is not null)
            {
                state.IsClearing = true;
                try { tree.SelectedNode = null; }
                finally { state.IsClearing = false; }
            }
        });
    }

    private static void QueueDeferredClear(DataGridView grid, GridState state)
    {
        if (!grid.IsHandleCreated || state.ClearQueued) return;
        state.ClearQueued = true;
        grid.BeginInvoke(() =>
        {
            state.ClearQueued = false;
            if (!grid.IsDisposed && !state.HasExplicitSelection) Clear(grid);
        });
    }

    private static bool IsPopupControl(Control clicked)
    {
        for (Control? c = clicked; c is not null; c = c.Parent)
        {
            if (c is ToolStripDropDown) return true;
            if (c is Form { FormBorderStyle: FormBorderStyle.None, ShowInTaskbar: false }) return true;
        }
        return false;
    }

    private static bool ShouldPreserveSelection(DataGridView grid, Control clicked)
    {
        if (clicked is Button) return true;
        if (!IsRowDetailInputForm(grid.FindForm())) return false;
        return IsInputControl(clicked)
            || (clicked.Parent is UiField && clicked.Controls.Cast<Control>().Any(IsInputControl));
    }

    private static bool IsRowDetailInputForm(Form? form)
        => form is ReaderAccountForm or RenewForm or ViolationCalcForm or FineReceiptForm or VoidViolationForm or FeedbackForm;

    private static bool IsInputControl(Control c)
        => c is TextBoxBase or ComboBox or DateTimePicker or NumericUpDown or CheckBox or RadioButton;
}
