using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

// The caption is a separate, completely click-through window, including the letters.
internal sealed class Notice : Form
{
    readonly float scale;
    readonly LayeredSurface surface;
    readonly Font font;
    string message;
    long until;
    Point lastLocation;
    public Notice(float scale)
    {
        this.scale=scale;
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None; ShowInTaskbar=false; TopMost=true;
        Text="Lumi 的提示";
        ClientSize=new Size((int)Math.Ceiling(304*scale),(int)Math.Ceiling(74*scale));
        surface=new LayeredSurface(ClientSize);
        font=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
    }
    protected override bool ShowWithoutActivation { get {return true;} }
    protected override CreateParams CreateParams
    {
        get { var p=base.CreateParams; p.ExStyle|=0x80000|0x20|0x80|0x08000000; return p; }
    }
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    public void Say(string words,long now,int duration)
    {
        message=words;until=now+duration;
        using(Graphics g=Graphics.FromImage(surface.Canvas))
        {
            g.Clear(Color.Transparent);g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            float wide=Math.Min(284,Math.Max(86,g.MeasureString(words,font).Width+31));
            float high=g.MeasureString(words,font,(int)(wide-24)).Height+15;
            high=Math.Min(58,Math.Max(33,high));
            RectangleF r=new RectangleF((304-wide)/2,66-high,wide,high);
            using(GraphicsPath p=Handbook.Rounded(r,13))
            using(var paper=new SolidBrush(Color.FromArgb(249,254,251,241)))
            using(var edge=new Pen(Color.FromArgb(191,168,133),1))
            using(var color=new SolidBrush(Handbook.Ink))
            using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            {
                g.FillPath(paper,p);g.DrawPath(edge,p);
                r.Inflate(-10,-2);g.DrawString(words,font,color,r,center);
            }
        }
        lastLocation=new Point(int.MinValue,int.MinValue);
    }
    public void ClearNotice() { message=null; if(Visible) Hide(); }
    public void Sync(Point head,Rectangle area,long now)
    {
        if(message==null || now>=until){ClearNotice();return;}
        int x=Math.Max(area.Left,Math.Min(area.Right-Width,head.X-Width/2)), y=head.Y-Height;
        if(y<area.Top) y=area.Top;
        Point next=new Point(x,y);
        if(!Visible || next!=lastLocation)
        {
            Location=next;
            surface.Present(Handle,next);
            if(!Visible) Show();
            lastLocation=next;
        }
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){surface.Dispose();font.Dispose();}base.Dispose(disposing);
    }
}
