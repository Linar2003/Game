using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(FallingObject),typeof(Rigidbody))]
public sealed class RoutePlatform : MonoBehaviour
{
    const float Step = 12.5f;
    const float Limit = 21f;
    const int Rows = 16;
    const int Front = 2;
    const float FieldHeight = 72f;
    float speed, top, visibleHeight;
    Vector3 fullSize, center;
    static readonly List<RoutePlatform> pieces = new List<RoutePlatform>(256);
    public bool IsWall { get; private set; }
    public bool IsFrontWall { get; private set; }
    Rigidbody body;

    struct Placement
    {
        public int row, kind, reachable;
        public Vector3 center, size;
    }
    static readonly List<Placement> plan = new List<Placement>(80);

    public static float PlatformLimit { get; private set; }
    public static float PlayerLimit => PlatformLimit;
    static Material lava;
    static LaserPatrol patrol;

    public static bool HitLaser(CharacterController player, Vector3 before)
        => patrol != null && patrol.Advance(player, before);

    static void DrawLake()
    {
        lava=new Material(Resources.Load<Shader>("LavaLake"));
        var lake=GameObject.CreatePrimitive(PrimitiveType.Quad);
        lake.name="Lava lake";
        var collider=lake.GetComponent<Collider>();
        collider.enabled=false;
        Destroy(collider);
        lake.transform.SetPositionAndRotation(new Vector3(0,PlatformLimit,106),Quaternion.Euler(90,0,0));
        lake.transform.localScale=new Vector3(540,760,1);
        var renderer=lake.GetComponent<Renderer>();
        renderer.sharedMaterial=lava;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }
    static Material ice,sky,flakes;
    static void Ice(Renderer renderer,Color arrow,int kind)
    {
        renderer.sharedMaterial=ice;
        var props=new MaterialPropertyBlock();
        props.SetVector("_Arrow",arrow.linear);
        props.SetFloat("_Kind",kind);
        renderer.SetPropertyBlock(props);
    }

    static void Winter(Transform start, Transform finish)
    {
        ice=new Material(Resources.Load<Shader>("FrostBlock"));
        sky=new Material(Resources.Load<Shader>("AlpineSky"));
        flakes=new Material(Resources.Load<Shader>("Snowflake"));
        RenderSettings.skybox=sky;
        Ice(start.GetComponent<Renderer>(),new Color(.08f,.78f,.46f),3);
        Ice(finish.GetComponent<Renderer>(),new Color(1f,.49f,.045f),3);

        var snow=new GameObject("Snowfall").AddComponent<ParticleSystem>();
        snow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        snow.transform.position=new Vector3(-5,45,105);
        snow.transform.rotation=Quaternion.Euler(90,0,0);
        var main=snow.main;
        main.duration=32;
        main.loop=true;
        main.prewarm=true;
        main.startLifetime=32;
        main.startSize=new ParticleSystem.MinMaxCurve(.055f,.19f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(3,4.6f);
        main.maxParticles=6200;
        var shape=snow.shape;
        shape.shapeType=ParticleSystemShapeType.Box;
        shape.scale=new Vector3(72,250,1);
        var emission=snow.emission;
        emission.rateOverTime=186;
        var drift=snow.velocityOverLifetime;
        drift.enabled=true;
        drift.space=ParticleSystemSimulationSpace.World;
        drift.x=.52f;
        drift.z=-.25f;
        var renderer=snow.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=flakes;
        renderer.maxParticleSize=.009f;
        snow.Play();
    }

    public static void ReleaseMaterials()
    {
        patrol?.Release();
        patrol = null;
        if(lava) Destroy(lava);
        if(ice) Destroy(ice);
        if(sky) Destroy(sky);
        if(flakes) Destroy(flakes);
    }

    public static void BeginCourse()
    {
        pieces.Clear();
        var source = Object.FindAnyObjectByType<ObjectSpawner>();
        if (!source || source.PrefabObjects.Count == 0) return;
        source.enabled = false;

        PlatformLimit=source.destroyHeight;
        var start=Widen("A_Start",16f);
        DrawLake();
        var finish=Widen("B_Finish",27f);
        finish.localScale=new Vector3(27f,110f,finish.localScale.z);
        finish.position=new Vector3(finish.position.x,-49f,finish.position.z);

        Winter(start,finish);
        for (int attempt=0; attempt<16; attempt++)
        {
            plan.Clear();
            Scatter(source);
            if (HasChoices()) break;
        }
        foreach (var point in plan)
        {
            int layers=point.kind==0 ? 4 : 3;
            float rate=Random.Range(3.1f,4.1f);
            for(int i=0;i<layers;i++)
                Spawn(source,point,rate,i*(FieldHeight+point.size.y)/layers);
        }
        patrol = new LaserPatrol(PlatformLimit, FieldHeight, FlightLanes(source.transform.position.z));
        Physics.SyncTransforms();
    }

    static (float depth, float width)[] FlightLanes(float zOffset)
    {
        var gaps = new List<(float depth, float width)>(Rows);
        for (int row = 3; row <= Rows; row++)
        {
            float back = float.NegativeInfinity, front = float.PositiveInfinity;
            foreach (var p in plan)
            {
                if (p.row < row) back = Mathf.Max(back, p.center.z + p.size.z * .5f);
                else front = Mathf.Min(front, p.center.z - p.size.z * .5f);
            }
            if (front - back > .28f) gaps.Add(((back + front) * .5f, front - back));
        }

        var selected = new (float depth, float width)[4];
        var best = new (float depth, float width)[4];
        float bestCost = float.PositiveInfinity;
        void Choose(int stage, int start, float previous, float cost)
        {
            if (stage == selected.Length)
            {
                bestCost = cost;
                selected.CopyTo(best, 0);
                return;
            }
            for (int i = start; i <= gaps.Count - (selected.Length - stage); i++)
            {
                var gap = gaps[i];
                if (stage == 3 && gap.width < 1.1f) continue;
                float distance = gap.depth - previous;
                float tempo = (distance - 40f) / 14f;
                float offset = (gap.depth - (stage + 1) * 40f) / 21f;
                float next = cost + tempo * tempo + offset * offset;
                if (distance < 20f) next += 18f;
                if (stage != 1) next += gap.width < 1.1f ? 2.9f : Mathf.Max(0, 1.8f - gap.width) * 1.4f;
                if (next >= bestCost) continue;
                selected[stage] = (gap.depth + zOffset, gap.width);
                Choose(stage + 1, i + 1, gap.depth, next);
            }
        }
        Choose(0, 0, 0f, 0f);
        if (float.IsInfinity(bestCost))
            throw new System.InvalidOperationException("The course has no clear laser lanes.");
        return best;
    }

    static bool HasChoices()
    {
        int exits=0, mask=0;
        for (int i=0; i<plan.Count; i++)
        {
            var p=plan[i];
            if (p.kind!=0 && p.kind!=Front) continue;
            if (p.row==1) p.reachable=p.center.x < -4 ? 1 : p.center.x > 4 ? 4 : 2;
            for (int j=i-1;j>=0 && plan[j].row>=p.row-1;j--)
            {
                var q=plan[j];
                if(q.row!=p.row-1 || q.reachable==0) continue;
                float dx=Mathf.Max(0,Mathf.Abs(p.center.x-q.center.x)-(p.size.x+q.size.x)*0.5f+2f);
                float dz=p.center.z-q.center.z-(p.size.z+q.size.z)*0.5f+2f;
                if(dx*dx+dz*dz<121f) p.reachable|=q.reachable;
            }
            plan[i]=p;
            if (p.row==Rows && p.reachable!=0) { exits++; mask|=p.reachable; }
        }
        return exits>=2 && mask==7;
    }

    static void Scatter(ObjectSpawner source)
    {
        int remaining = 0, side = 1;
        float line = 0f;
        bool afterRun = false;
        for (int row=1;row<=Rows;row++)
        {
            if (row==1 || row==Rows)
            {
                for (int i=-1;i<=1;i++)
                    Place(source,row, i*9.75f + Random.Range(-.45f,.45f),
                          row*Step + (row==1 ? -1.4f : 0f) + Random.Range(-.45f,.45f),row==Rows || i!=0 ? Front : 0,false);
                continue;
            }
            bool transfer = remaining>0;
            if (!transfer && !afterRun && row<=Rows-2 && Random.value<.97f)
            {
                remaining=Mathf.Min(Random.Range(2,4),Rows-row);
                side=Random.value<.5f ? -1 : 1;
                line=Random.Range(-13f,13f);
            }
            bool wall=remaining>0;
            float anchor=wall ? line : Random.Range(-5.2f,5.2f);
            float z=row*Step;
            bool hasDeck=false;
            if(wall)
            {
                Place(source,row,anchor,z,side,transfer);
                remaining--;
                side=-side;
            }
            else
            {
                Place(source,row,anchor,z+Random.Range(-1.4f,1.4f),0,false);
                hasDeck=true;
            }
            bool hasClimb=false;
            int firstSide=Random.value<.5f ? -1 : 1;
            for(int pass=0;pass<2;pass++)
            {
                int sign=pass==0 ? firstSide : -firstSide;
                float x=anchor;
                while(true)
                {
                    x+=sign*Random.Range(9.3f,10.9f);
                    if(Mathf.Abs(x)>Limit) break;
                    bool front=!hasClimb || (hasDeck && Random.value<.67f);
                    if(front) hasClimb=true; else hasDeck=true;
                    Place(source,row,x,z+Random.Range(-1.45f,1.45f),front?Front:0,false);
                }
            }
            afterRun=wall && remaining==0;
        }
    }

    static Transform Widen(string objectName,float width)
    {
        var pad=GameObject.Find(objectName);
        if(!pad) throw new MissingReferenceException(objectName);
        var s=pad.transform.localScale;
        pad.transform.localScale=new Vector3(width,s.y,s.z);
        return pad.transform;
    }

    static void Place(ObjectSpawner source,int row,float x,float z,int kind,bool transfer)
    {
        float y;
        Vector3 size;
        if(Mathf.Abs(kind)==1)
        {
            float extra=transfer ? 7.25f : 0f;
            z-=extra*.5f;
            x+=kind*1.35f;
            size=new Vector3(.7f,20f,13f+extra);
            y=5.3f;
        }
        else if(kind==Front)
        {
            size=new Vector3(8f,16f,6f);
            y=Random.Range(-3.6f,-2.5f);
        }
        else
        {
            size=new Vector3(Random.Range(7.3f,8.7f),.7f,Random.Range(7.5f,8.5f));
            y=Random.Range(.15f,.8f);
        }
        y+=(row-1)*1.65f+3f;
        plan.Add(new Placement { row=row, kind=kind, center=new Vector3(x,y,z), size=size });
    }

    static void Spawn(ObjectSpawner source, Placement point,float rate,float offset)
    {
        int kind=point.kind, row=point.row;
        Vector3 size=point.size;
        var prefabs=source.PrefabObjects;
        var obj=Instantiate(prefabs[Random.Range(0,prefabs.Count)],source.transform.position,Quaternion.identity);
        var part=obj.GetComponent<RoutePlatform>();
        part.IsWall=Mathf.Abs(kind)==1;
        part.IsFrontWall=kind==Front;
        part.fullSize=size;
        part.speed=rate;
        
        obj.GetComponent<FallingObject>().enabled=false;
        part.body=obj.GetComponent<Rigidbody>();
        part.body.interpolation=RigidbodyInterpolation.None;
        part.body.collisionDetectionMode=CollisionDetectionMode.Discrete;
        part.body.useGravity=false;
        part.body.isKinematic=true;

        var renderer=obj.GetComponent<Renderer>();
        Color arrow=part.IsWall ? new Color(1f,.28f,.08f)
            : part.IsFrontWall ? new Color(1f,.8f,.05f) : renderer.sharedMaterial.GetColor("_BaseColor");
        Ice(renderer,arrow,part.IsWall ? 1 : part.IsFrontWall ? 2 : 0);
        obj.name=(part.IsWall?"Wall ":part.IsFrontWall?"Climb ":"Drop ")+row;
        part.center=source.transform.position+point.center;
        part.top=PlatformLimit+Mathf.Repeat(part.center.y+size.y*.5f+offset-PlatformLimit,FieldHeight+size.y);
        part.ApplyHeight(true);
        pieces.Add(part);
    }

    void ApplyHeight(bool teleport)
    {
        float upper=Mathf.Min(top,PlatformLimit+FieldHeight);
        float lower=Mathf.Max(top-fullSize.y,PlatformLimit);
        float height=Mathf.Clamp(upper-lower,.001f,fullSize.y);
        if(fullSize.y-height<.00001f) height=fullSize.y;
        if(visibleHeight!=height)
        {
            transform.localScale=new Vector3(fullSize.x,height,fullSize.z);
            visibleHeight=height;
        }
        center.y=upper-height*.5f;
        if(teleport) body.position=center;
        else body.MovePosition(center);
    }

    public static void Advance()
    {
        float dt=Time.fixedDeltaTime;
        foreach(var p in pieces)
        {
            p.top-=p.speed*dt;
            bool wrap=p.top<=PlatformLimit;
            if(wrap) p.top+=FieldHeight+p.fullSize.y;
            p.ApplyHeight(wrap);
        }
    }
}




