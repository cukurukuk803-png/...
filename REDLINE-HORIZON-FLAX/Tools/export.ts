import {roads,spots,tunnel,bridge,spawn} from './src/world/roads'
import {courses} from './src/racing/Race'
import {writeFileSync} from 'node:fs'
let out = [roads.length]
for(let r of roads) {
 out.push(r.width,r.length,r.stops.length)
 for (let {x,y,z,a} of r.stops) out.push(x,y,z,a)
}
let data = Buffer.from(new Float32Array(out).buffer).toString("base64")
let f=(n:number)=>n.toFixed(5)+'f'
writeFileSync(process.argv[2],`// Generated from ZIP world/roads.ts and racing/Race.ts. SI, original XZ frame.
namespace Redline;
internal static class Survey
{
    public const float CoastSpawn = ${f(spawn)};
    public static readonly (int road,float distance)[] Spots = { ${spots.map(([i,d])=>'('+i+','+f(d)+')').join(', ')} };
    public static readonly Course[] Courses = {
${courses.map(c=>'        new("'+c.name+'",'+f(c.start)+','+f(c.end)+','+c.gates.length+'),').join('\n')}
    };
    public static bool Tunnel(float d) => d is > ${f(tunnel[0])} and < ${f(tunnel[1])} or > 6410 and < 6720;
    public static bool Bridge(float d) => d is > ${f(bridge[0])} and < ${f(bridge[1])} or > 7510 and < 7780 or > 430 and < 584;
    public static readonly string[] Data = {
${data.match(/.{1,4096}/g)!.map(v=>'        "'+v+'",').join('\n')}
    };
}
`)
console.log(roads.reduce((d,r)=>d+r.length,0),out.length,courses.map(c=>[c.start,c.end]),spots)
