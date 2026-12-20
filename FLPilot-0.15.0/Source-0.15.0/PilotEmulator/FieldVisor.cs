using System.Drawing.Drawing2D;
using System.Numerics;
using FLTestClient;

internal sealed class FieldVisor : Control
{
    private RockInspectionSnapshot? current;
    private bool overview;
    internal void UseOverview(bool value){overview=value;Invalidate();}
    internal FieldVisor()
    {
        DoubleBuffered=true;
        ResizeRedraw=true;
        BackColor=Color.FromArgb(16,25,38);
        ForeColor=Color.FromArgb(221,231,243);
        Dock=DockStyle.Fill;
    }
    internal void ShowField(RockInspectionSnapshot? value)
    {
        if(ReferenceEquals(current,value))return;
        current=value;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        if(current is not {} s)
        {
            TextRenderer.DrawText(g,"Выберите поле на вкладке «Астероидные поля». После прибытия нажмите «Добыча».\nСерия идёт до команды «Стоп» или «Стоп всем».",
                Font,Rectangle.Inflate(ClientRectangle,-18,-12),ForeColor,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
            return;
        }

        if(!overview&&s.Rocks.Count!=0){DrawPerspective(g,s);return;}
        float width=(ClientSize.Width-30)/2f, height=ClientSize.Height-20;
        if(width<70||height<76)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Draw(new RectangleF(10,10,width,height),"Сверху · X / Z",false);
        Draw(new RectangleF(width+20,10,width,height),"Сбоку · X / Y",true);

        void Draw(RectangleF area,string projection,bool side)
        {
            using var frame=new Pen(Color.FromArgb(62,90,116));
            using var grid=new Pen(Color.FromArgb(39,61,82));
            using var aim=new Pen(Color.Gold,1.5f){DashStyle=DashStyle.Dash};
            using var shipTrail=new Pen(Color.Aquamarine,1.5f);
            using var drift=new Pen(Color.FromArgb(137,160,188));
            using var pale=new SolidBrush(ForeColor);
            using var player=new SolidBrush(Color.Aquamarine);
            using var amber=new SolidBrush(Color.Gold);
            using var fill=new SolidBrush(Color.FromArgb(38,57,77));

            var saved=g.Save();
            g.SetClip(area);
            g.DrawRectangle(frame,area.X,area.Y,area.Width,area.Height);
            float max=Math.Max(s.Radius+25,Vector3.Distance(s.Center,s.Ship)+15);
            if(s.Cargo.Count>0)max=Math.Max(max,Math.Min(400,s.Cargo.Max(c=>Vector3.Distance(c.Position,s.Center))+12));
            float scale=Math.Min(area.Width-22,area.Height-64)/(max*2f);
            var mid=new PointF(area.X+area.Width/2,area.Y+area.Height/2+4);
            PointF Map(Vector3 v)
            {
                v-=s.Center;
                return new PointF(mid.X+v.X*scale,mid.Y-(side?v.Y:v.Z)*scale);
            }
            g.DrawLine(grid,area.Left,mid.Y,area.Right,mid.Y);
            g.DrawLine(grid,mid.X,area.Top+25,mid.X,area.Bottom-25);
            var fieldRadius=s.Radius*scale;
            g.DrawEllipse(grid,mid.X-fieldRadius,mid.Y-fieldRadius,fieldRadius*2,fieldRadius*2);
            var ship=Map(s.Ship);
            foreach(var r in s.Rocks)
            {
                var mark=Map(r.Position);
                float radius=Math.Max(2.5f,r.Radius*scale);
                bool selected=r.Id==s.TargetId;
                var trail=Map(r.Position+r.Velocity*3);
                g.DrawLine(selected?aim:drift,mark,trail);
                g.FillEllipse(selected?amber:fill,mark.X-radius,mark.Y-radius,radius*2,radius*2);
                g.DrawEllipse(selected?aim:drift,mark.X-radius,mark.Y-radius,radius*2,radius*2);
                if(selected)
                {
                    g.DrawLine(aim,ship,mark);
                    g.DrawString($"#{r.Id}",Font,amber,mark.X+radius+3,mark.Y-12);
                }
            }
            if(s.Impact is {} impact){
                var p=Map(impact.Point);
                g.DrawEllipse(aim,p.X-7,p.Y-7,14,14);
            }
            if(s.Tracer is {} tracer)g.DrawLine(shipTrail,ship,Map(tracer.Position));
            int labeled=0;
            foreach(var c in s.Cargo){
                var p=Map(c.Position);
                if(!area.Contains(p))continue;
                g.FillRectangle(Brushes.DeepSkyBlue,p.X-3,p.Y-3,7,7);
                if(labeled++<3)g.DrawString($"#{c.Id} · {c.Units}",Font,Brushes.DeepSkyBlue,p.X+6,p.Y-10);
            }
            var next=Map(s.Ship+s.Velocity*2);
            g.DrawLine(shipTrail,ship,next);
            g.FillPolygon(player,[new PointF(ship.X,ship.Y-6),new PointF(ship.X-5,ship.Y+5),new PointF(ship.X+5,ship.Y+5)]);
            g.DrawString(projection,Font,pale,area.X+8,area.Y+5);
            g.DrawString("▲ пилот   ● камень   ■ груз FLServer",Font,pale,area.X+8,area.Bottom-20);
            g.Restore(saved);
        }
    }

    private void DrawPerspective(Graphics g,RockInspectionSnapshot s)
    {
        if(Width<140||Height<88)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var grid=new Pen(Color.FromArgb(52,79,98));
        using var contact=new Pen(Color.FromArgb(132,160,185));
        using var focus=new Pen(Color.Gold,1.6f);
        using var path=new Pen(Color.Aquamarine,2);
        using var amber=new SolidBrush(Color.Gold);
        using var text=new SolidBrush(ForeColor);
        var mid=new PointF(Width*.5f,Height*.5f);
        float scale=Height*.82f;
        PointF Screen(Vector3 v)=>new(mid.X+scale*v.X,mid.Y-scale*v.Y);
        bool Project(Vector3 p,out Vector3 v)=>FieldCamera.Project(s.Ship,s.Orientation,p,out v)&&
            Math.Abs(v.X*scale)<Width*.65f&&Math.Abs(v.Y*scale)<Height*.72f;
        g.DrawRectangle(grid,5,5,Width-11,Height-11);
        g.DrawLine(grid,mid.X-17,mid.Y,mid.X+17,mid.Y);
        g.DrawLine(grid,mid.X,mid.Y-17,mid.X,mid.Y+17);
        int visible=0;
        foreach(var r in s.Rocks.OrderByDescending(r=>Vector3.DistanceSquared(r.Position,s.Ship))){
            if(!Project(r.Position,out var v))continue;
            visible++;
            var p=Screen(v);
            float radius=Math.Clamp(scale*r.Radius/v.Z,2,Height*.48f);
            bool picked=r.Id==s.TargetId;
            var pen=picked?focus:contact;
            g.DrawEllipse(pen,p.X-radius,p.Y-radius,2*radius,2*radius);
            g.DrawEllipse(pen,p.X-radius*.45f,p.Y-radius,radius*.9f,2*radius);
            g.DrawEllipse(pen,p.X-radius,p.Y-radius*.42f,2*radius,radius*.84f);
            if(picked)g.DrawString($"#{r.Id}   {s.Gap:F0} м",Font,amber,p.X+radius+6,p.Y-radius-3);
        }
        int labeled=0;
        foreach(var c in s.Cargo){
            if(!Project(c.Position,out var marker))continue;
            var p=Screen(marker);
            g.DrawRectangle(Pens.DeepSkyBlue,p.X-5,p.Y-5,10,10);
            if(labeled++<3)g.DrawString($"#{c.Id} · {c.Units} ед.",Font,Brushes.DeepSkyBlue,p.X+8,p.Y+6);
        }
        if(s.Tracer is {} tr&&Project(tr.Position,out var head)){
            var p=Screen(head);
            if(Project(tr.Position-tr.Velocity*.055f,out var tail))g.DrawLine(path,Screen(tail),p);
            g.DrawEllipse(path,p.X-3,p.Y-3,6,6);
        }
        if(s.Impact is {} hit&&Project(hit.Point,out var contactPoint)){
            var p=Screen(contactPoint);
            g.DrawEllipse(focus,p.X-10,p.Y-10,20,20);
            g.DrawLine(focus,p.X-7,p.Y-7,p.X+7,p.Y+7);
            g.DrawLine(focus,p.X-7,p.Y+7,p.X+7,p.Y-7);
        }
        g.DrawString(s.Mining is null?"ЛОКАЛЬНАЯ МОДЕЛЬ":"СЕТЕВАЯ ДОБЫЧА",Font,text,16,14);
        g.DrawString($"В кадре {visible} из {s.Rocks.Count}   ·   {s.Status}",Font,text,16,35);
        if(s.Mining is {LastObject:>0} net)g.DrawString($"Последний груз FLServer  #{net.LastObject}",Font,text,16,Height-31);
        else if(s.Impact.HasValue)g.DrawString("Пересечение с SUR",Font,amber,16,Height-31);
    }
}
