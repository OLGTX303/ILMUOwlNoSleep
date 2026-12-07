"""Local development bridge for C's published MQTT contract; no Unity emulation."""
import os, time, json, math, threading, uuid, asyncio
from datetime import datetime, timezone, timedelta
from contextlib import asynccontextmanager
from fastapi import FastAPI, HTTPException, Request
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field
import paho.mqtt.client as mqtt

ROOT = "platform/v1"
SCENES = {"smart-home", "smart-parking", "smart-traffic", "smart-sorting"}
FRESH = 12
lock = threading.RLock()
indexes, states, telemetry, cameras, commands, frames = {}, {}, {}, {}, {}, {}
connected = False

def iso(t):
    return t.isoformat(timespec="milliseconds").replace("+00:00", "Z")

def valid_id(v):
    return isinstance(v, str) and 0 < len(v) <= 160 and not any(c in v for c in "/+#")

def ingest(topic, data, retained=False):
    p = topic.split("/")
    if len(p) < 5 or "/".join(p[:2]) != ROOT or p[2] not in SCENES or not isinstance(data, dict):
        return
    scene = p[2]
    with lock:
        if p[3:] == ["twin", "index"] and data.get("scenario_id") == scene and data.get("simulation") is True:
            if isinstance(data.get("devices"), list):
                indexes[scene] = {d["device_id"]: d for d in data["devices"][:200] if isinstance(d, dict) and valid_id(d.get("device_id"))}
        elif len(p) == 6 and p[3] == "devices" and valid_id(p[4]):
            key = (scene, p[4])
            if data.get("device_id") != p[4]:
                return
            if p[5] == "state" and data.get("scenario_id") == scene and data.get("simulation") is True:
                states[key] = data
            elif p[5] == "telemetry" and not retained and data.get("scenario_id") == scene and data.get("simulation") is True:
                telemetry[key] = (time.monotonic(), data)
            elif p[5] == "acks":
                cmd = commands.get(data.get("command_id"))
                if cmd and cmd["scene"] == scene and cmd["device_id"] == p[4] and cmd["status"] not in {"completed","rejected","failed","expired"} and data.get("status") in {"accepted","completed","rejected","failed","expired"}:
                    cmd.update(status=data["status"], message=data.get("message",""))
                    cmd["acks"].append(data["status"])
        elif len(p) == 6 and p[3] == "cameras" and p[5] == "metadata" and not retained and data.get("scenario_id") == scene:
            cameras[(scene,p[4])] = (time.monotonic(),data)
        elif len(p) == 6 and p[3] == "cameras" and p[5] == "frame" and not retained and data.get("scenario_id") == scene and isinstance(data.get("data"), str):
            frames[(scene,p[4])] = (time.monotonic(),data)  # latest JPEG (base64) + detections from C's virtual camera

def fresh(scene, did):
    t = telemetry.get((scene,did))
    s = states.get((scene,did),{})
    return bool(connected and t and time.monotonic()-t[0] < FRESH and s.get("online") is not False)

def snapshot(scene):
    with lock:
        items = []
        for did,d in indexes.get(scene,{}).items():
            t = telemetry.get((scene,did))
            st = states.get((scene,did),{})
            items.append({**d, "online":fresh(scene,did), "state":st.get("state",d.get("state",{})), "telemetry":t[1].get("readings",{}) if t else {}, "last_seen_seconds":round(time.monotonic()-t[0],1) if t else None})
        cs = [{**v[1],"fresh":bool(connected and time.monotonic()-v[0]<FRESH)} for k,v in cameras.items() if k[0]==scene and k[1] in indexes.get(scene,{})]
        return {"scenario_id":scene,"broker_connected":connected,"online":any(d["online"] for d in items),"devices":items,"cameras":cs,"mode":"unity_mqtt_development"}

def check_params(schema,p):
    if not isinstance(schema,dict) or schema.get("type","object")!="object":
        raise HTTPException(422,"Unsupported action schema")
    props=schema.get("properties",{})
    if not isinstance(props,dict) or any(k not in props for k in p) or any(k not in p for k in schema.get("required",[])):
        raise HTTPException(422,"Missing or unexpected command parameters")
    for k,v in p.items():
        s=props[k]; typ=s.get("type")
        good=(typ in ("number","integer") and type(v) in (float,int) and math.isfinite(v) and (typ!="integer" or int(v)==v)) or (typ=="string" and isinstance(v,str)) or (typ=="boolean" and type(v)==bool)
        if not good: raise HTTPException(422,"Invalid parameter: "+k)
        if typ in ("number","integer") and (v<s.get("minimum",-math.inf) or v>s.get("maximum",math.inf)): raise HTTPException(422,"Parameter out of range: "+k)
        if "enum" in s and v not in s["enum"]: raise HTTPException(422,"Invalid parameter choice: "+k)
        if isinstance(v,str) and len(v)>min(1000,s.get("maxLength",1000)): raise HTTPException(422,"Parameter too long: "+k)

client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id="owl-web-twin-"+uuid.uuid4().hex[:8])
def on_connect(c,u,f,rc,p):
    global connected
    with lock: connected = not rc.is_failure
    if connected:
        c.subscribe([(ROOT+"/+/twin/index",1),(ROOT+"/+/devices/+/state",1),(ROOT+"/+/devices/+/telemetry",1),(ROOT+"/+/devices/+/acks",1),(ROOT+"/+/cameras/+/metadata",1),(ROOT+"/+/cameras/+/frame",0)])
def on_disconnect(c,u,f,rc,p):
    global connected
    with lock:
        connected=False
        telemetry.clear()
        cameras.clear()
        frames.clear()
def on_message(c,u,m):
    try:
        if len(m.payload)<2000000: ingest(m.topic,json.loads(m.payload),m.retain)
    except (ValueError,TypeError,KeyError,AttributeError): pass
client.on_connect=on_connect; client.on_disconnect=on_disconnect; client.on_message=on_message
@asynccontextmanager
async def lifespan(app):
    if os.getenv("TWIN_MQTT_USER"): client.username_pw_set(os.environ["TWIN_MQTT_USER"],os.getenv("TWIN_MQTT_PASSWORD"))
    client.connect_async(os.getenv("TWIN_MQTT_HOST","127.0.0.1"),int(os.getenv("TWIN_MQTT_PORT","1883")),60)
    client.loop_start()
    yield
    client.disconnect();client.loop_stop()
app=FastAPI(title="OWL Unity development bridge",lifespan=lifespan)
@app.middleware("http")
async def local_only(request:Request,call_next):
    # Browser writes must use the local same-origin Vite proxy; no CORS.
    origin=request.headers.get("origin")
    if request.method not in ("GET","HEAD","OPTIONS") and origin and origin not in {"http://127.0.0.1:5173","http://localhost:5173","http://127.0.0.1:8002","http://localhost:8002"}:
        from fastapi.responses import JSONResponse
        return JSONResponse({"detail":"Development bridge: untrusted origin"},403)
    return await call_next(request)
def check_scene(scene):
    if scene not in SCENES: raise HTTPException(404,"Unknown scenario")
@app.get("/health")
def health(): return {"broker_connected":connected,"mode":"development"}
@app.get("/scenes/{scene}")
def scene_state(scene:str):
    check_scene(scene);return snapshot(scene)
class Control(BaseModel):
    device_id:str
    action:str
    parameters:dict=Field(default_factory=dict)
@app.post("/scenes/{scene}/commands")
def command(scene:str,body:Control):
    check_scene(scene)
    with lock:
        did=body.device_id
        d=indexes.get(scene,{}).get(did)
        if not d or not fresh(scene,did):raise HTTPException(409,"Unity device not currently reporting fresh telemetry")
        action=next((a for a in d.get("actions",[]) if a.get("name")==body.action),None)
        if not action:raise HTTPException(422,"Action not advertised by Unity")
        check_params(action.get("parameters",{}),body.parameters)
        now=datetime.now(timezone.utc);cid=str(uuid.uuid4())
        for k in list(commands):
            if time.monotonic()-commands[k]["created"]>300:commands.pop(k,None)
        if any(c["scene"]==scene and c["device_id"]==did and c["status"] in {"submitted","accepted"} and time.monotonic()-c["created"]<35 for c in commands.values()):raise HTTPException(409,"A command is still awaiting acknowledgment")
        commands[cid]={"command_id":cid,"scene":scene,"device_id":did,"status":"submitted","message":"","acks":[],"created":time.monotonic()}
        payload={"schema_version":"1.0","command_id":cid,"device_id":did,"issued_at":iso(now),"expires_at":iso(now+timedelta(seconds=30)),"action":body.action,"parameters":body.parameters,"requested_by":"owl-web-dev","simulation":True}
        info=client.publish(f"{ROOT}/{scene}/devices/{did}/commands",json.dumps(payload),qos=1,retain=False)
        if info.rc!=mqtt.MQTT_ERR_SUCCESS:
            commands.pop(cid,None);raise HTTPException(503,"MQTT publish failed")
        return {"command_id":cid,"status":"submitted"}
@app.get("/scenes/{scene}/cameras/{cam}/stream")
async def camera_stream(scene:str,cam:str):
    """EventSource: one `frame` event per new Unity frame, {frame_id,width,height,encoding,data(base64),objects}."""
    check_scene(scene)
    if not valid_id(cam): raise HTTPException(404,"Unknown camera")
    async def events():
        last=None
        while True:
            with lock: f=frames.get((scene,cam))
            if f and f[0]!=last and time.monotonic()-f[0]<FRESH:
                last=f[0]
                body={k:f[1].get(k) for k in ("frame_id","occurred_at","width","height","encoding","data","objects")}
                yield "event: frame\ndata: "+json.dumps(body)+"\n\n"
            elif not f or time.monotonic()-f[0]>=FRESH:
                yield ": waiting for Unity frames\n\n"
                await asyncio.sleep(1.0); continue
            await asyncio.sleep(0.1)
    return StreamingResponse(events(),media_type="text/event-stream",headers={"Cache-Control":"no-cache","X-Accel-Buffering":"no"})
@app.get("/commands/{cid}")
def get_command(cid:str):
    with lock:
        c=commands.get(cid)
        if not c:raise HTTPException(404,"Unknown command")
        return {k:v for k,v in c.items() if k!="created"}
