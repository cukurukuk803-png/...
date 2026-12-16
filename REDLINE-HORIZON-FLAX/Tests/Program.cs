using Redline;
using System;
using System.Linq;
using System.Diagnostics;
using static System.MathF;
if(args.Contains("--maps")) foreach(Map id in Enum.GetValues<Map>()) Cartography.Draw(id);
int checks=0;
void Check(bool ok,string name)
{
    if(!ok) throw new Exception(name);
    checks++; Console.WriteLine($"PASS  {name}");
}
var car=new Vehicle();
void Run(float seconds,Pedals pedals,float wet=0,Ground ground=Ground.Asphalt)
{
    for(int i=0;i<seconds*120;i++) car.Dynamics(pedals,ground,wet);
}
var gas=new Pedals(1);
Run(3,gas);
Check(car.Speed is >90 and <117,$"launch {car.Speed:F1} km/h");
Run(52,gas); Check(car.Speed is >290 and <315 && car.Gear==8,$"8th {car.Speed:F1} km/h");
Run(1,new(0,1)); Check(car.V>0 && car.Speed<280,"braking");
Run(9,new(0,1)); Check(car.V<0 && car.Gear==-1,"reverse");
car.Reset(default); car.Manual=true; Run(5,gas); Check(car.Gear==1,"manual hold");
car.Shift(1); Check(car.Gear==2,"shift");
car.V=60; // Match tests/car.test.ts steering fixture
Run(.35f,new(0,0,1)); Check(car.Steer<.06f && car.P.A>0,"speed sensitive steering");
car.Manual=false; car.Reset(default); Run(3,gas); float dry=car.Speed;
Run(.7f,new(0,0,1,true)); Check(car.Score>0 && Abs(car.Angle)>.1f,"drift and score");
car.Reset(default); Run(3,gas,1); Check(car.Speed<dry,"rain grip");
car.Reset(default); Run(3,gas,0,Ground.Gravel); Check(car.Speed<dry,"gravel grip");
car.Collide(0,1); Check(car.V<0 && car.Impact>0,"wall impulse");
var main=new Land(Map.Horizon);
Check(Land.Roads.Length==16 && Abs(Land.Roads.Sum(r=>r.Length)-71093.56f)<.1f,"survey");
for(int i=0;i<7;i++)
{
    Pose p=main.Spawn(i);
    Check(Land.Region(p.X,p.Z)==i && Land.Nearest(p.X,p.Z).Edge<0,Land.Regions[i]);
}
for(int i=0;i<4;i++)
{
    var race=new Race(i,false);
    for(float d=race.Course.Start;d<=race.Course.Finish+1;d+=.5f) race.Tick(Land.Spine.At(d,3),.015f);
    Check(race.Finished && race.Grid.All(b=>b.D>race.Course.Start+500),race.Course.Name);
    var trial=new Race(i,true);
    trial.Tick(Land.Spine.At(trial.Course.Gate(0)+40),4);
    Check(trial.Missed && trial.Grid.Length==0 && trial.Recover().Distance(trial.Marker)<26,"miss and recover");
}
foreach(Map id in new[]{Map.Hills,Map.Valley,Map.Drift})
{
    var land=new Land(id);
    float lo=float.MaxValue,hi=float.MinValue; int steep=0;
    for(int z=-land.Half;z<land.Half;z+=10)
    for(int x=-land.Half;x<land.Half;x+=10)
    {
        float h=land.Height(x,z); lo=Min(lo,h); hi=Max(hi,h);
        if (Abs(land.Height(x+5,z)-h)>1) steep++;
    }
    Check(hi-lo>35 && steep>0,$"{id} range {lo:F1}–{hi:F1} m");
    for(int i=0;i<3;i++)
    {
        car.Reset(land.Spawn(i)); var origin=car.P;
        for(int n=0;n<720;n++)
        {
            car.Dynamics(gas,land.Surface(car.P.X,car.P.Z),0);
            car.Place(land,car.P.Offset(car.Side*Vehicle.Dt,car.V*Vehicle.Dt));
        }
        Check(car.P.Distance(origin)>10 && car.P.Y==land.Height(car.P.X,car.P.Z),$"{id} spawn {i} driving");
    }
}
var game=new Drive();
game.Select(Map.Horizon,0,1);
for(int i=0;i<120;i++) game.Tick(gas,0);
Check(game.Drivers.Length==14 && game.Drivers.Any(b=>b.D>0),"traffic population");
foreach(Map id in new[]{Map.Valley,Map.Drift,Map.Hills})
{
    game.Select(id,1,1);
    for(int i=0;i<600;i++) game.Tick(gas,.5f);
    Check(game.Car.P.Distance(game.Origin)>6 && game.Event==null && game.Drivers.Length==0,"isolated "+id);
    game.Reset(true);
    Check(game.Car.Speed==0 && game.Car.P==game.Origin,"return to "+id);
}
for(int i=0;i<4;i++)
{
    var race=new Race(i,true);
    game.Select(Map.Horizon,0,1,race);
    for(int j=0;j<300;j++) game.Tick(gas,0);
    Check(game.Car.P==race.Start && race.Time<0,"start lock "+i);
    for(float d=race.Course.Start;d<race.Course.Finish+1;d+=.5f)
        race.Tick(Land.Spine.At(d,3),.015f);
    Check(race.Finished && race.Rank==1,"trial gates "+i);
}
int deckSamples=0;
foreach(var p in Land.Spine.Points)
{
    var c=Land.Nearest(p.X,p.Z);
    if(!c.Bridge) continue;
    if(main.FloorAt(p.X,p.Z)-main.Height(p.X,p.Z)>29) deckSamples++;
}
Check(deckSamples>120,"bridge support above ground "+deckSamples);
Console.WriteLine($"{checks} checks. Peak test process RSS {Process.GetCurrentProcess().PeakWorkingSet64/1048576f:F1} MiB.");
