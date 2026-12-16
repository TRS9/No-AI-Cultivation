using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>How a freely laid Spirit Pipe shapes its centerline.</summary>
    public enum PipeRoutingMode
    {
        // Keep Rounded at zero: older saves have no mode field and deserialize to zero.
        Rounded = 0,
        Direct = 1,
        RightAngle = 2,
        Curved = 3
    }

    /// <summary>Shared by preview, pricing and built runs, so all three use the same route.</summary>
    public static class SpiritPipeRoute
    {
        public static string ModeLabel(PipeRoutingMode mode) => mode switch
        {
            PipeRoutingMode.Direct => "Direct",
            PipeRoutingMode.RightAngle => "90° bends",
            PipeRoutingMode.Curved => "Curved",
            _ => "Rounded bends"
        };

        public struct Socket
        {
            public Vector3 point, normal;
            public Socket(Vector3 point, Vector3 normal) { this.point=point; this.normal=normal.normalized; }
        }

        public static Socket Endpoint(MonoBehaviour machine, Vector3 towards, bool output)
        {
            // A pipe couples to another pipe at its free end, carrying on in the same
            // direction, so a chain reads as one continuous line rather than two runs
            // meeting at a bounding box.
            if(machine is SpiritPipe chained)
            {
                var visual=chained.GetComponent<SpiritPipeVisual>();
                var laid=visual!=null&&visual.IsLaidOut?visual.Route:null;
                if(laid!=null&&laid.Count>=2)
                {
                    // Output = the far end the run delivers to; input = the head it is fed at.
                    Vector3 coupling=output?laid[^1]:laid[0];
                    Vector3 outward=output?laid[^1]-laid[^2]:laid[0]-laid[1];
                    if(outward.sqrMagnitude<.000001f)outward=Vector3.right;
                    return new Socket(coupling,outward.normalized);
                }
                if(chained.IsOpenEnded)return new Socket(chained.OpenEndPoint,(chained.OpenEndPoint-machine.transform.position).normalized);
            }

            MachinePipeSocket best=null;float score=float.PositiveInfinity;
            foreach(var socket in machine.GetComponentsInChildren<MachinePipeSocket>())
            {
                // A legacy bidirectional marker cannot put both ends in the same place.
                // Prefer dedicated ports; unsupported/legacy geometry uses opposite sides below.
                if(output ? !socket.providesOutput || socket.acceptsInput : !socket.acceptsInput || socket.providesOutput) continue;
                float candidate=Vector3.Distance(socket.transform.position,towards);
                if(candidate<score){score=candidate;best=socket;}
            }
            if(best) return new Socket(best.transform.position,best.transform.forward);
            // Legacy/custom machines: use visible geometry rather than oversized interaction colliders.
            Bounds bounds=SpiritPipeVisual.MachineBounds(machine);
            Vector3 center=bounds.center;center.y=Mathf.Clamp(bounds.min.y+SpiritPipeVisual.AnchorHeight,bounds.min.y+.2f,bounds.max.y-.1f);
            Vector3 direction=machine.transform.right*(output?1:-1);direction.y=0;
            if(direction.sqrMagnitude<.001f) direction=Vector3.right*(output?1:-1);
            direction.Normalize();
            var ray=new Ray(center+direction*200,-direction);
            Vector3 point=bounds.IntersectRay(ray,out float distance)?ray.GetPoint(distance):center;
            return new Socket(point-direction*.025f,direction);
        }

        public static List<Vector3> Between(MonoBehaviour source,MonoBehaviour destination)
            => Between(source, destination, PipeRoutingMode.Rounded);

        public static List<Vector3> Between(MonoBehaviour source,MonoBehaviour destination,PipeRoutingMode mode)
        {
            var a=Endpoint(source,destination.transform.position,true);
            var b=Endpoint(destination,a.point,false);
            return Build(a,b,CouplingBounds(source,a),CouplingBounds(destination,b),mode);
        }

        /// <summary>
        /// What a run must route around at one end. A machine is routed around its housing;
        /// a pipe has no housing to avoid — only the coupling itself — and using a laid run's
        /// bounds would push every chained run on a long detour around the whole upstream pipe.
        /// </summary>
        static Bounds CouplingBounds(MonoBehaviour endpoint,Socket socket)
            => endpoint is SpiritPipe?new Bounds(socket.point,Vector3.one*.12f):SpiritPipeVisual.MachineBounds(endpoint);

        public static List<Vector3> Build(Socket a,Socket b,Bounds? source=null,Bounds? destination=null)
            => Build(a, b, source, destination, PipeRoutingMode.Rounded);

        public static List<Vector3> Build(Socket a,Socket b,Bounds? source,Bounds? destination,PipeRoutingMode mode)
        {
            if (mode == PipeRoutingMode.Direct)
                return Direct(a, b);
            if (mode == PipeRoutingMode.RightAngle)
                return RightAngle(a, b);
            if (mode == PipeRoutingMode.Curved)
                return Curved(a, b);
            return BuildRounded(a, b, source, destination);
        }

        private static List<Vector3> BuildRounded(Socket a,Socket b,Bounds? source=null,Bounds? destination=null)
        {
            var points=new List<Vector3>();
            if(Vector3.Distance(a.point,b.point)<.08f){points.Add(a.point);points.Add(b.point+Vector3.up*.01f);return points;}
            float height=Mathf.Max(a.point.y,b.point.y);
            Bounds sa=source??new Bounds(a.point,Vector3.zero), sb=destination??new Bounds(b.point,Vector3.zero);
            // Clearance includes the rounding radius; a rounded corner cannot cut into a machine.
            sa.Expand(.95f);sb.Expand(.95f);
            Vector3 start=Exit(a,sa),end=Exit(b,sb);start.y=end.y=height;
            var candidates=new List<List<Vector3>> { new(){start,end}, new(){start,new Vector3(start.x,height,end.z),end},new(){start,
                new Vector3(end.x,height,start.z),end} };
            float left=Mathf.Min(sa.min.x,sb.min.x)-.3f,right=Mathf.Max(sa.max.x,sb.max.x)+.3f;
            float back=Mathf.Min(sa.min.z,sb.min.z)-.3f,front=Mathf.Max(sa.max.z,sb.max.z)+.3f;
            foreach(float z in new[]{back,front})candidates.Add(new(){start,new Vector3(start.x,height,z),new Vector3(end.x,height,z),end});
            foreach(float x in new[]{left,right})candidates.Add(new(){start,new Vector3(x,height,start.z),new Vector3(x,height,end.z),end});
            List<Vector3> best=null;float shortest=float.PositiveInfinity;
            foreach(var candidate in candidates)
            {
                candidate.RemoveAll(p=>!float.IsFinite(p.x)||!float.IsFinite(p.z));
                for(int i=candidate.Count-1;i>0;i--)if((candidate[i]-candidate[i-1]).sqrMagnitude<.00001f)candidate.RemoveAt(i);
                if(candidate.Count<2)continue;
                // Do not fold a pipe back on its own socket. Use an outside elbow instead.
                if(Vector3.Dot((candidate[1]-candidate[0]).normalized,a.normal)<-.7f ||
                   Vector3.Dot((candidate[^2]-candidate[^1]).normalized,b.normal)<-.7f)continue;
                bool clear=true;float length=0;
                for(int i=1;i<candidate.Count;i++)
                {
                    length+=Vector3.Distance(candidate[i-1],candidate[i]);
                    if(CrossesFootprint(candidate[i-1],candidate[i],sa)||CrossesFootprint(candidate[i-1],candidate[i],sb))
                    {
                        clear=false;
                        break;
                    }
                }
                if(clear&&length<shortest){shortest=length;best=candidate;}
            }
            // Tight/rotated layouts can require an overhead bridge rather than cutting through a housing.
            if(best==null)
            {
                float top=Mathf.Max(sa.max.y,sb.max.y)+.3f;
                start.y=a.point.y;end.y=b.point.y;
                return Round(new(){a.point,start,new Vector3(start.x,top,start.z),new Vector3(end.x,top,end.z),end,b.point});
            }
            // Route in plan first; distribute elevation over the run, keeping a straight,
            // level socket lead at each end. Previously start/end were raised immediately,
            // which produced the small zigzags and tilted couplings beside low machines.
            var flatA=a.point;var flatB=b.point;flatA.y=flatB.y=height;
            points.Add(flatA);points.AddRange(best);points.Add(flatB);
            return Grade(Round(points),a.point.y,b.point.y);
        }

        private static List<Vector3> Direct(Socket a, Socket b)
        {
            if (Vector3.Distance(a.point, b.point) < .08f)
                return new List<Vector3> { a.point, b.point + Vector3.up * .01f };
            return new List<Vector3> { a.point, b.point };
        }

        private static List<Vector3> RightAngle(Socket a, Socket b)
        {
            var first = new List<Vector3> { a.point, new Vector3(b.point.x, a.point.y, a.point.z), b.point };
            var second = new List<Vector3> { a.point, new Vector3(a.point.x, a.point.y, b.point.z), b.point };
            RemoveDuplicatePoints(first);
            RemoveDuplicatePoints(second);
            float firstLength = Length(first), secondLength = Length(second);
            return firstLength <= secondLength ? first : second;
        }

        private static List<Vector3> Curved(Socket a, Socket b)
        {
            var delta = b.point - a.point;
            float distance = delta.magnitude;
            float handle = Mathf.Clamp(distance * .42f, .75f, 6f);
            var forward = a.normal.sqrMagnitude > .001f ? a.normal : delta.normalized;
            var backward = b.normal.sqrMagnitude > .001f ? b.normal : -delta.normalized;
            var c1 = a.point + forward.normalized * handle;
            var c2 = b.point + backward.normalized * handle;
            int steps = Mathf.Clamp(Mathf.CeilToInt(distance * 1.5f), 10, 28);
            var points = new List<Vector3>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float one = 1f - t;
                points.Add(one * one * one * a.point + 3f * one * one * t * c1 +
                           3f * one * t * t * c2 + t * t * t * b.point);
            }
            return points;
        }

        private static void RemoveDuplicatePoints(List<Vector3> points)
        {
            for (int i = points.Count - 1; i > 0; i--)
                if ((points[i] - points[i - 1]).sqrMagnitude < .00001f) points.RemoveAt(i);
        }

        static Vector3 Exit(Socket socket,Bounds bounds)
        {
            var far=socket.point+socket.normal*200;
            var ray=new Ray(far,-socket.normal);
            var boundary=bounds.IntersectRay(ray,out float distance)?ray.GetPoint(distance):socket.point;
            return socket.point+socket.normal*Mathf.Max(1f,Vector3.Dot(boundary-socket.point,socket.normal)+.12f);
        }
        static bool CrossesFootprint(Vector3 a,Vector3 b,Bounds bounds)
        {
            a.y=b.y=0;var center=bounds.center;center.y=0;bounds.center=center;
            var size=bounds.size;size.y=2;bounds.size=size;
            float length=Vector3.Distance(a,b);if(length<.001f)return false;
            bounds.Expand(-.015f);
            return bounds.Contains((a+b)*.5f)||(bounds.IntersectRay(new Ray(a,(b-a)/length),out float d)&&d<length-.01f);
        }
        static List<Vector3> Round(List<Vector3> raw)
        {
            var clean=new List<Vector3>();
            foreach(var p in raw)if(clean.Count==0||Vector3.Distance(clean[^1],p)>.005f)clean.Add(p);
            // Remove redundant collinear points before rounding; retain actual socket endpoints.
            for(int i=clean.Count-2;i>0;i--)
                if(Vector3.Dot((clean[i]-clean[i-1]).normalized,(clean[i+1]-clean[i]).normalized)>.999f)clean.RemoveAt(i);
            var result=new List<Vector3>{clean[0]};
            for(int i=1;i<clean.Count-1;i++)
            {
                var incoming=(clean[i]-clean[i-1]).normalized;var outgoing=(clean[i+1]-clean[i]).normalized;
                float angle=Vector3.Angle(incoming,outgoing)*Mathf.Deg2Rad;
                if(angle<.001f){result.Add(clean[i]);continue;}
                float tangent=Mathf.Tan(angle*.5f);
                float trim=Mathf.Min(.65f*tangent,Vector3.Distance(clean[i-1],clean[i])*.45f,Vector3.Distance(clean[i+1],clean[i])*.45f);
                float radius=trim/Mathf.Max(.001f,tangent);
                var from=clean[i]-incoming*trim;var to=clean[i]+outgoing*trim;
                var axis=Vector3.Cross(incoming,outgoing).normalized;
                if(axis.sqrMagnitude<.1f){result.Add(clean[i]);continue;}
                var center=from+Vector3.Cross(axis,incoming)*radius;
                result.Add(from);
                int steps=Mathf.Max(4,Mathf.CeilToInt(angle*Mathf.Rad2Deg/7.5f));
                for(int k=1;k<=steps;k++)
                    result.Add(k==steps?to:center+Quaternion.AngleAxis(angle*Mathf.Rad2Deg*k/steps,axis)*(from-center));
            }
            result.Add(clean[^1]);return result;
        }
        static List<Vector3> Grade(List<Vector3> flat,float startHeight,float endHeight)
        {
            float length=Length(flat),lead=Mathf.Min(.8f,length*.2f),distance=0;
            var result=new List<Vector3>();
            Vector3 At(Vector3 p,float d)
            {
                float t=Mathf.Clamp01((d-lead)/Mathf.Max(.001f,length-2*lead));
                float smooth=t*t*t*(t*(t*6-15)+10);
                p.y=Mathf.Lerp(startHeight,endHeight,smooth);return p;
            }
            result.Add(At(flat[0],0));
            for(int i=1;i<flat.Count;i++)
            {
                float span=Vector3.Distance(flat[i-1],flat[i]);
                int steps=Mathf.Abs(startHeight-endHeight)>.001f?Mathf.Max(1,Mathf.CeilToInt(span/.3f)):1;
                for(int k=1;k<=steps;k++)result.Add(At(Vector3.Lerp(flat[i-1],flat[i],(float)k/steps),distance+span*k/steps));
                distance+=span;
            }
            return result;
        }
        public static float Length(IReadOnlyList<Vector3> points)
        {
            float length=0;for(int i=1;i<points.Count;i++)length+=Vector3.Distance(points[i-1],points[i]);return length;
        }
    }
}
