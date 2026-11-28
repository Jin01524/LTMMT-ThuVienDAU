using System.Drawing.Drawing2D;

namespace ThuVienDAU.Presentation;

public sealed class UiStack : Panel
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Gap { get; set; } = 16;
    public UiStack(params Control[] children) { DoubleBuffered=true; BackColor=Color.Transparent; Controls.AddRange(children); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); var y=Padding.Top;
        var count=0;
        foreach(Control child in Controls)
        {
            if(IsHandleCreated&&Visible&&!child.Visible)continue;
            var width=Math.Max(0,ClientSize.Width-Padding.Horizontal);
            if(child is FlowLayoutPanel)child.MaximumSize=new Size(width,0);
            child.SetBounds(Padding.Left,y,width,child.Height); child.PerformLayout(); y+=child.Height+UiTheme.Px(Gap);
            count++;
        }
        var height=y+Padding.Bottom-(count>0?UiTheme.Px(Gap):0);
        if(!AutoScroll&&Height!=height)Height=Math.Max(1,height);
        if(AutoScroll)AutoScrollMinSize=new Size(0,height);
    }
    protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);PerformLayout();}
}

public sealed class UiCard : Panel
{
    private readonly Label heading;
    private readonly Control body;
    private readonly int step;
    public UiCard(string title,Control content,int step=0)
    {
        this.step=step;DoubleBuffered=true;BackColor=Color.White;Padding=UiTheme.Insets(20);body=content;heading=Ui.Label(title,17,true);
        Controls.Add(heading);Controls.Add(body);body.SizeChanged+=(_,_)=>{if(!Disposing&&!IsDisposed)PerformLayout();};
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);if(heading is null||body is null)return;heading.SetBounds(UiTheme.Px(step>0?57:20),UiTheme.Px(19),Math.Max(0,Width-UiTheme.Px(step>0?77:40)),UiTheme.Px(25));
        body.SetBounds(UiTheme.Px(20),UiTheme.Px(59),Math.Max(0,Width-UiTheme.Px(40)),body.Height);body.PerformLayout();
        var height=body.Bottom+UiTheme.Px(20);if(Height!=height)Height=height;
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using var path=UiTheme.Round(new(0,0,Width-1,Height-1),8);using var pen=new Pen(UiTheme.Line);e.Graphics.DrawPath(pen,path);if(step>0){var rect=UiTheme.Rect(20,18,27,27);using var brush=new SolidBrush(UiTheme.Tint);e.Graphics.FillEllipse(brush,rect);TextRenderer.DrawText(e.Graphics,step.ToString(),UiTheme.Font(14,FontStyle.Bold),rect,UiTheme.Primary,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}}
}

public sealed class UiInputRow : Panel
{
    private readonly Control field;
    private readonly Button[] buttons;
    public UiInputRow(Control field,params Button[] buttons){this.field=field;this.buttons=buttons;Controls.Add(field);Controls.AddRange(buttons);BackColor=Color.Transparent;Height=field.Height;foreach(var button in buttons)UiTheme.StyleButton(button);}
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);if(field is null||buttons is null)return;
        var widths=buttons.Select(b=>Math.Max(UiTheme.Px(70),b.GetPreferredSize(Size.Empty).Width)).ToArray();
        var total=widths.Sum()+UiTheme.Px(8)*Math.Max(0,buttons.Length-1);
        field.SetBounds(0,0,Math.Max(UiTheme.Px(70),Width-total-UiTheme.Px(10)),field.Height);
        var x=Width-total;for(int i=0;i<buttons.Length;i++){buttons[i].AutoSize=false;buttons[i].SetBounds(x,Math.Max(0,field.Height-UiTheme.Px(42)),widths[i],UiTheme.Px(42));x+=widths[i]+UiTheme.Px(8);}Height=field.Height;
    }
}

public sealed class UiColumns : Panel
{
    private readonly Control[] children;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float FirstFraction { get; set; } = .5f;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int StackBelow { get; set; } = 700;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Gap { get; set; } = 16;
    public UiColumns(params Control[] children){this.children=children;DoubleBuffered=true;BackColor=Color.Transparent;Controls.AddRange(children);}
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);if(children is null||children.Length==0)return;
        if(Width<UiTheme.Px(StackBelow)){var y=0;foreach(var child in children){child.SetBounds(0,y,Width,child.Height);child.PerformLayout();y+=child.Height+UiTheme.Px(Gap);}if(Height!=y-UiTheme.Px(Gap))Height=Math.Max(1,y-UiTheme.Px(Gap));}
        else{var x=0;var height=0;for(int i=0;i<children.Length;i++){var width=children.Length==2?(i==0?(int)((Width-UiTheme.Px(Gap))*FirstFraction):Width-UiTheme.Px(Gap)-(int)((Width-UiTheme.Px(Gap))*FirstFraction)):(Width-UiTheme.Px(Gap)*(children.Length-1))/children.Length;var child=children[i];child.SetBounds(x,0,width,child.Height);child.PerformLayout();height=Math.Max(height,child.Height);x+=width+UiTheme.Px(Gap);}if(Height!=height)Height=Math.Max(1,height);}
    }
}

public sealed class UiField : Panel
{
    private readonly Label label;
    private readonly Panel frame=new(){BackColor=Color.White};
    private readonly Control input;
    public UiField(string title,Control input,int inputHeight=42)
    {
        this.input=input;BackColor=Color.Transparent;Height=UiTheme.Px(inputHeight+29);label=Ui.Label(title,14,true);
        input.Dock=DockStyle.None;input.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        if(input is TextBox text&&!text.Multiline){text.BorderStyle=BorderStyle.None;if(text.ReadOnly)frame.BackColor=Color.FromArgb(245,242,240);}
        frame.Controls.Add(input);Controls.Add(label);Controls.Add(frame);
        frame.Paint+=(_,e)=>{using var pen=new Pen(input.Enabled?UiTheme.InputLine:UiTheme.Line);using var shape=UiTheme.Round(new(0,0,frame.Width-1,frame.Height-1),5);e.Graphics.DrawPath(pen,shape);};
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);if(label is null||input is null)return;label.SetBounds(0,0,Width,UiTheme.Px(21));frame.SetBounds(0,UiTheme.Px(28),Width,Height-UiTheme.Px(28));
        var multiline=input is TextBox t&&t.Multiline;
        input.SetBounds(UiTheme.Px(11),multiline?UiTheme.Px(8):Math.Max(UiTheme.Px(6),(frame.Height-input.PreferredSize.Height)/2),Math.Max(1,Width-UiTheme.Px(22)),multiline?frame.Height-UiTheme.Px(16):Math.Min(frame.Height-UiTheme.Px(12),input.PreferredSize.Height));
        if(input is CheckBox)input.SetBounds(UiTheme.Px(10),UiTheme.Px(7),Math.Max(1,Width-UiTheme.Px(20)),frame.Height-UiTheme.Px(14));
    }
}

public static class Ui
{
    public static Label Label(string text,float size=14,bool bold=false,int height=24)=>new(){Text=text,Font=UiTheme.Font(size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=UiTheme.Text,BackColor=Color.Transparent,Height=UiTheme.Px(height),AutoSize=false,TextAlign=ContentAlignment.MiddleLeft};
    public static Control Note(string text,string kind="")
    {
        var label=Label(text,13,false,62);label.Padding=new Padding(UiTheme.Px(14),UiTheme.Px(9),UiTheme.Px(14),UiTheme.Px(9));label.BackColor=kind=="warn"?Color.FromArgb(255,245,220):kind=="success"?Color.FromArgb(234,245,237):Color.FromArgb(248,245,243);label.ForeColor=kind=="warn"?UiTheme.Warning:kind=="success"?UiTheme.Success:UiTheme.Muted;return label;
    }
    public static UiField Field(string title,Control input,int height=42)=>new(title,input,height);
    public static UiStack Stack(params Control[] children)=>new(children);
    public static UiCard Card(string title,Control child,int step=0)=>new(title,child,step);
    public static Panel Grid(Control control,int height=300){control.Dock=DockStyle.Fill;var panel=new Panel{Height=UiTheme.Px(height),BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle};panel.Controls.Add(control);return panel;}
    public static FlowLayoutPanel Actions(params Button[] buttons)
    {
        var panel=new FlowLayoutPanel{Height=UiTheme.Px(44),AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,BackColor=Color.Transparent,Margin=Padding.Empty};
        foreach(var button in buttons){button.Dock=DockStyle.None;button.AutoSize=true;button.Margin=new Padding(0,0,UiTheme.Px(8),0);button.Height=UiTheme.Px(42);UiTheme.StyleButton(button);panel.Controls.Add(button);}return panel;
    }
    public static Button Button(string text,Action action,bool primary=false){var button=new Button{Text=text,AutoSize=true,Height=UiTheme.Px(42)};button.Click+=(_,_)=>action();if(primary)UiTheme.PrimaryButton(button);else UiTheme.StyleButton(button);return button;}
    public static Button AsyncButton(string text,Func<Task> action,bool primary=false){var b=new Button{Text=text,AutoSize=true,Height=UiTheme.Px(42)};b.Click+=async(_,_)=>{b.Enabled=false;try{await action();}finally{if(!b.IsDisposed)b.Enabled=true;}};if(primary)UiTheme.PrimaryButton(b);else UiTheme.StyleButton(b);return b;}
    public static void Page(Form form,string introduction,Control content,Control? footer=null)
    {
        form.SuspendLayout();form.Controls.Clear();form.BackColor=UiTheme.Canvas;
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(0),BackColor=UiTheme.Canvas,Name="PageScroll"};
        var intro=Label(introduction,14,false,24);intro.ForeColor=UiTheme.Muted;
        var stack=new UiStack(string.IsNullOrEmpty(introduction)?[content]:[intro,content]){Name="PageBody",Margin=Padding.Empty};scroll.Controls.Add(stack);
        var resizeQueued=false;
        void FitContent(){if(scroll.IsDisposed)return;stack.Width=Math.Max(0,scroll.ClientSize.Width);stack.PerformLayout();scroll.AutoScrollMinSize=new Size(0,stack.Height+UiTheme.Px(16));scroll.PerformLayout();}
        scroll.ClientSizeChanged+=(_,_)=>
        {
            // Scrollbars change ClientSize during layout. Refit after that layout
            // completes so stale child bounds cannot leave a horizontal scrollbar.
            if(!scroll.IsHandleCreated){FitContent();return;}
            if(resizeQueued)return;resizeQueued=true;
            scroll.BeginInvoke(()=>{resizeQueued=false;FitContent();});
        };
        stack.SizeChanged+=(_,_)=>{scroll.AutoScrollMinSize=new Size(0,stack.Height+UiTheme.Px(16));};
        form.Controls.Add(scroll);
        if(footer is not null){footer.Dock=DockStyle.Bottom;footer.Height=Math.Max(UiTheme.Px(66),footer.Height);form.Controls.Add(footer);}
        form.ResumeLayout(true);
    }
    public static Panel Footer(string text,params Button[] buttons)
    {
        var panel=new Panel{Name="PageFooter",Height=UiTheme.Px(68),BackColor=UiTheme.Canvas,Padding=new Padding(0,UiTheme.Px(12),0,UiTheme.Px(12))};var label=Label(text,13,false,44);label.ForeColor=UiTheme.Muted;
        var actions=Actions(buttons);actions.Name="FooterActions";actions.AutoSize=false;actions.WrapContents=false;actions.FlowDirection=FlowDirection.LeftToRight;panel.Controls.Add(label);panel.Controls.Add(actions);
        panel.Resize+=(_,_)=>{var preferred=actions.GetPreferredSize(Size.Empty);actions.Size=new Size(preferred.Width,UiTheme.Px(44));actions.Location=new Point(Math.Max(0,panel.Width-actions.Width),UiTheme.Px(12));label.SetBounds(0,UiTheme.Px(10),Math.Max(0,actions.Left-UiTheme.Px(14)),UiTheme.Px(46));};
        panel.Paint+=(_,e)=>{using var pen=new Pen(UiTheme.Line);e.Graphics.DrawLine(pen,0,0,panel.Width,0);};return panel;
    }
}
