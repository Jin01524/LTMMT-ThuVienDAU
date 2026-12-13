using System.Runtime.CompilerServices;

namespace ThuVienDAU.Presentation;

public sealed record UiDropdownOption(string Value,string Label,object? Tag=null);

public sealed class UiSearchDropdown : IDisposable
{
    private const int WmLButtonDown=0x0201,WmRButtonDown=0x0204,WmNcLButtonDown=0x00A1,WmMouseActivate=0x0021,MaNoActivate=3;
    private sealed class PopupForm : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp=base.CreateParams;
                cp.ExStyle|=0x08000000|0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==WmMouseActivate){m.Result=(IntPtr)MaNoActivate;return;}
            base.WndProc(ref m);
        }
    }

    private sealed class PopupListBox : ListBox
    {
        public PopupListBox()=>SetStyle(ControlStyles.Selectable,false);
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==WmMouseActivate){m.Result=(IntPtr)MaNoActivate;return;}
            base.WndProc(ref m);
        }
    }

    private sealed class OutsideClickFilter(UiSearchDropdown owner) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if(m.Msg is not (WmLButtonDown or WmRButtonDown or WmNcLButtonDown))return false;
            if(!owner.IsOpen)return false;
            var pt=Cursor.Position;
            if(owner.popup.Bounds.Contains(pt))return false;
            var anchor=owner.Anchor;
            if(!anchor.IsDisposed&&anchor.Visible&&anchor.RectangleToScreen(anchor.ClientRectangle).Contains(pt))return false;
            owner.Close();
            return false;
        }
    }

    private static readonly ConditionalWeakTable<TextBox,UiSearchDropdown> Instances=[];
    private readonly TextBox box;
    private readonly Control? barToExclude;
    private readonly Func<string,Task<UiDropdownOption[]?>> provideOptions;
    private readonly Action<UiDropdownOption>? onPicked;
    private readonly Action<string>? onTyped;
    private readonly bool editable;
    private readonly PopupForm popup;
    private readonly ListBox list;
    private readonly Label emptyLabel;
    private readonly OutsideClickFilter clickFilter;
    private Form? trackedOwner;
    private bool filterInstalled,suppressText,disposed;
    private int requestSeq,hoverIndex=-1;

    public bool IsOpen => !popup.IsDisposed && popup.Visible;
    public ListBox OptionList => list;
    public UiDropdownOption[] CurrentOptions { get; private set; } = [];

    private Control Anchor => box.Parent is Panel frame && !ReferenceEquals(frame,barToExclude) ? frame : box;

    private UiSearchDropdown(TextBox box,Func<string,Task<UiDropdownOption[]?>> provideOptions,Action<UiDropdownOption>? onPicked,Action<string>? onTyped,Control? barToExclude,bool editable)
    {
        this.box=box;this.provideOptions=provideOptions;this.onPicked=onPicked;this.onTyped=onTyped;this.barToExclude=barToExclude;this.editable=editable;
        clickFilter=new OutsideClickFilter(this);

        list=new PopupListBox
        {
            Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,IntegralHeight=false,
            DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=UiTheme.Px(34),Font=UiTheme.Font(13),
            BackColor=Color.White,ForeColor=UiTheme.Text,TabStop=false
        };
        emptyLabel=new Label
        {
            Dock=DockStyle.Fill,Text="Không có mục phù hợp",Font=UiTheme.Font(13),
            ForeColor=UiTheme.Muted,BackColor=Color.White,TextAlign=ContentAlignment.MiddleLeft,
            Padding=new Padding(UiTheme.Px(12),0,UiTheme.Px(12),0),Visible=false
        };
        popup=new PopupForm
        {
            FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,
            BackColor=UiTheme.Line,Padding=new Padding(1),KeyPreview=false
        };
        popup.Controls.Add(list);
        popup.Controls.Add(emptyLabel);

        list.DrawItem+=DrawListItem;
        list.MouseMove+=(_,e)=>{int idx=e.X>=0&&e.X<list.ClientSize.Width?list.IndexFromPoint(e.Location):ListBox.NoMatches;if(idx!=hoverIndex){hoverIndex=idx;list.Invalidate();}};
        list.MouseLeave+=(_,_)=>{if(hoverIndex!=-1){hoverIndex=-1;list.Invalidate();}};
        list.MouseDown+=(_,e)=>
        {
            if(e.Button!=MouseButtons.Left)return;
            if(e.X<0||e.X>=list.ClientSize.Width||e.Y<0||e.Y>=list.ClientSize.Height)return;
            int idx=list.IndexFromPoint(e.Location);
            if(idx!=ListBox.NoMatches&&idx>=0&&idx<list.Items.Count&&list.Items[idx] is UiDropdownOption opt)
                CommitOption(opt);
        };

        box.Tag="ui-dropdown";
        box.BackColor=Color.White;
        box.ReadOnly=!editable;
        box.Cursor=editable?Cursors.IBeam:Cursors.Hand;
        if(!editable)
        {
            box.ShortcutsEnabled=false;
            box.KeyPress+=(_,e)=>e.Handled=true;
        }

        box.MouseDown+=(_,e)=>
        {
            if(e.Button!=MouseButtons.Left)return;
            if(!editable&&IsOpen){Close();return;}
            _=OpenAsync(editable?box.Text:"");
        };
        box.MouseWheel+=(_,e)=>
        {
            if(!IsOpen||list.Items.Count==0)return;
            int visibleRows=Math.Max(1,list.ClientSize.Height/Math.Max(1,list.ItemHeight));
            int maxTop=Math.Max(0,list.Items.Count-visibleRows);
            int delta=-Math.Sign(e.Delta)*3;
            list.TopIndex=Math.Clamp(list.TopIndex+delta,0,maxTop);
            if(e is HandledMouseEventArgs h)h.Handled=true;
        };
        box.TextChanged+=(_,_)=>
        {
            if(suppressText||!editable||!box.Enabled||box.IsDisposed||(!box.Focused&&!IsOpen))return;
            onTyped?.Invoke(box.Text);
            _=OpenAsync(box.Text);
        };
        box.KeyDown+=(_,e)=>
        {
            if(e.KeyCode==Keys.Down)
            {
                e.SuppressKeyPress=true;
                if(!IsOpen){_=OpenAsync(editable?box.Text:"");return;}
                if(list.Items.Count>0)list.SelectedIndex=Math.Min(list.Items.Count-1,Math.Max(0,list.SelectedIndex+1));
            }
            else if(e.KeyCode==Keys.Up&&IsOpen)
            {
                e.SuppressKeyPress=true;
                if(list.Items.Count>0)list.SelectedIndex=Math.Max(0,list.SelectedIndex<=0?0:list.SelectedIndex-1);
            }
            else if(e.KeyCode==Keys.Enter&&IsOpen)
            {
                if(list.SelectedIndex>=0&&list.SelectedIndex<list.Items.Count&&list.Items[list.SelectedIndex] is UiDropdownOption opt)
                {
                    e.SuppressKeyPress=true;
                    CommitOption(opt);
                }
            }
            else if(e.KeyCode==Keys.Escape&&IsOpen)
            {
                e.SuppressKeyPress=true;
                Close();
            }
            else if(!editable&&e.KeyCode==Keys.Space)
            {
                e.SuppressKeyPress=true;
                _=OpenAsync("");
            }
            else if(!editable&&e.KeyCode is Keys.Back or Keys.Delete)
            {
                e.SuppressKeyPress=true;
            }
        };
        box.EnabledChanged+=(_,_)=>{if(!box.Enabled)Close();};
        box.VisibleChanged+=(_,_)=>{if(!box.Visible)Close();};
        box.Leave+=(_,_)=>
        {
            if(!box.IsDisposed&&box.IsHandleCreated)
                box.BeginInvoke(()=>{if(!disposed&&!box.Focused&&!popup.ContainsFocus)Close();});
        };
        box.Disposed+=(_,_)=>Dispose();

        Control? hookedFrame=null;
        void AttachFrame()
        {
            if(box.Parent is Panel frame&&!ReferenceEquals(frame,barToExclude)&&!ReferenceEquals(hookedFrame,frame))
            {
                hookedFrame=frame;
                frame.MouseDown+=(_,e)=>
                {
                    if(e.Button!=MouseButtons.Left)return;
                    if(box.Enabled)box.Focus();
                    if(IsOpen)Close();
                    else _=OpenAsync(editable?box.Text:"");
                };
            }
        }
        box.ParentChanged+=(_,_)=>AttachFrame();
        AttachFrame();
        Instances.AddOrUpdate(box,this);
    }

    public static UiSearchDropdown? For(TextBox box)=>Instances.TryGetValue(box,out var value)?value:null;

    public static UiSearchDropdown Attach(TextBox box,Func<string,Task<UiDropdownOption[]?>> provideOptions,Action<UiDropdownOption>? onPicked=null,Action<string>? onTyped=null,Control? barToExclude=null,bool editable=true)
        => new(box,provideOptions,onPicked,onTyped,barToExclude,editable);

    public async Task OpenAsync(string query)
    {
        if(disposed||!box.Enabled||!box.Visible||box.IsDisposed)return;
        int seq=++requestSeq;
        var options=await provideOptions(query);
        if(options is null||seq!=requestSeq||disposed||!box.Enabled||box.IsDisposed)return;

        CurrentOptions=options;
        hoverIndex=-1;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach(var opt in options)list.Items.Add(opt);
            var exact=Array.FindIndex(options,o=>string.Equals(o.Value,box.Text.Trim(),StringComparison.OrdinalIgnoreCase));
            if(exact>=0)list.SelectedIndex=exact;
            else if(editable&&!string.IsNullOrWhiteSpace(query)&&options.Length>0)list.SelectedIndex=options[0].Value==""&&options.Length>1?1:0;
            else list.ClearSelected();
        }
        finally{list.EndUpdate();}

        emptyLabel.Visible=options.Length==0;
        list.Visible=options.Length>0;
        PositionPopup(options.Length);

        var owner=box.FindForm();
        HookOwner(owner);
        if(!popup.Visible)
        {
            if(owner is not null&&owner.Visible)popup.Show(owner);
            else popup.Show();
        }
        InstallFilter();
    }

    public void CommitOption(UiDropdownOption option)
    {
        suppressText=true;
        try
        {
            box.Text=option.Value;
            box.SelectionStart=box.Text.Length;
        }
        finally{suppressText=false;}
        Close();
        onPicked?.Invoke(option);
    }

    public void SetTextSilently(string value)
    {
        suppressText=true;
        try{box.Text=value;}
        finally{suppressText=false;}
    }

    public void Close()
    {
        UninstallFilter();
        if(!popup.IsDisposed&&popup.Visible)popup.Hide();
    }

    private void PositionPopup(int itemCount)
    {
        var anchor=Anchor;
        var pt=anchor.PointToScreen(Point.Empty);
        int width=Math.Max(anchor.Width,UiTheme.Px(340));
        int maxRows=8;
        int visibleRows=Math.Max(1,Math.Min(itemCount,maxRows));
        int bodyHeight=itemCount==0?UiTheme.Px(38):visibleRows*list.ItemHeight;
        int height=bodyHeight+2;
        var wa=Screen.FromControl(anchor).WorkingArea;
        int x=Math.Clamp(pt.X,wa.Left,Math.Max(wa.Left,wa.Right-width));
        int belowY=pt.Y+anchor.Height+UiTheme.Px(2);
        int y=belowY+height<=wa.Bottom?belowY:Math.Max(wa.Top,pt.Y-height-UiTheme.Px(2));
        popup.SetBounds(x,y,width,height);
    }

    private void DrawListItem(object? sender,DrawItemEventArgs e)
    {
        if(e.Index<0||e.Index>=list.Items.Count||list.Items[e.Index] is not UiDropdownOption opt)return;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        bool hovered=e.Index==hoverIndex&&!selected;
        var bg=selected?UiTheme.Tint:hovered?UiTheme.Canvas:Color.White;
        var fg=selected?UiTheme.Primary:UiTheme.Text;
        using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,e.Bounds);
        var bounds=new Rectangle(e.Bounds.X+UiTheme.Px(12),e.Bounds.Y,Math.Max(1,e.Bounds.Width-UiTheme.Px(24)),e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics,opt.Label,UiTheme.Font(13,selected?FontStyle.Bold:FontStyle.Regular),bounds,fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }

    private void HookOwner(Form? owner)
    {
        if(ReferenceEquals(trackedOwner,owner))return;
        UnhookOwner();
        trackedOwner=owner;
        if(owner is null)return;
        owner.LocationChanged+=OnOwnerMovedOrClosed;
        owner.SizeChanged+=OnOwnerMovedOrClosed;
        owner.Deactivate+=OnOwnerMovedOrClosed;
        owner.FormClosing+=OnOwnerMovedOrClosed;
    }

    private void UnhookOwner()
    {
        if(trackedOwner is null)return;
        trackedOwner.LocationChanged-=OnOwnerMovedOrClosed;
        trackedOwner.SizeChanged-=OnOwnerMovedOrClosed;
        trackedOwner.Deactivate-=OnOwnerMovedOrClosed;
        trackedOwner.FormClosing-=OnOwnerMovedOrClosed;
        trackedOwner=null;
    }

    private void OnOwnerMovedOrClosed(object? sender,EventArgs e)=>Close();

    private void InstallFilter()
    {
        if(filterInstalled)return;
        Application.AddMessageFilter(clickFilter);
        filterInstalled=true;
    }

    private void UninstallFilter()
    {
        if(!filterInstalled)return;
        Application.RemoveMessageFilter(clickFilter);
        filterInstalled=false;
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        Close();
        UnhookOwner();
        popup.Dispose();
    }
}
