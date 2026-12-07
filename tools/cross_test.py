"""Cross-member integration test (A backend, B AI engine, C Unity twin, D web) through the Vite proxy.
Needs: broker :1883, A :8000, B :8001, twin-bridge :8002, Vite :5173, Unity playing smart-traffic.
Run: python tools/cross_test.py  (needs paho-mqtt)"""
import json, time, urllib.request, threading
import paho.mqtt.client as mqtt
V="http://127.0.0.1:5173"; H={"Content-Type":"application/json","Origin":V}
ok=[];bad=[]
def call(m,u,b=None):
    r=urllib.request.Request(V+u,data=json.dumps(b).encode() if b is not None else (b"" if m=="POST" else None),headers=H,method=m)
    try:
        with urllib.request.urlopen(r,timeout=10) as x: return x.status,json.loads(x.read() or b"null")
    except urllib.error.HTTPError as e: return e.code,e.read().decode()[:200]
def check(name,cond,info=""):
    (ok if cond else bad).append(name); print(("PASS " if cond else "FAIL ")+name,str(info)[:220])
# spy on the broker
seen=[]
c=mqtt.Client(mqtt.CallbackAPIVersion.VERSION2,client_id="xtest")
c.on_message=lambda c,u,m: seen.append((m.topic,m.payload[:400]))
c.connect("127.0.0.1",1883);c.subscribe([("platform/v1/+/devices/+/commands",1),("platform/v1/+/devices/+/acks",1),("platform/v1/+/devices/+/telemetry",0)]);c.loop_start();time.sleep(1)
# D->A
s,d=call("GET","/backend/api/v1/devices");check("D->A device list",s==200 and d["count"]>0,d["count"] if s==200 else d)
s,t=call("POST","/backend/api/v1/devices/sensor-home-climate/simulate");check("D->A simulate publishes MQTT",s==200 and t["mqtt"]["published"],t.get("mqtt") if s==200 else t)
time.sleep(1);check("A telemetry visible on broker",any("sensor-home-climate/telemetry" in x[0] for x in seen))
s,cmd=call("POST","/backend/api/v1/devices/actuator-home-fan/commands",{"action":"set_speed","parameters":{"speed_pct":60}})
check("D->A command published",s==200,cmd)
time.sleep(2)
if s==200:
    s2,st=call("GET","/backend/api/v1/devices/commands/"+cmd["command_id"]);check("A command completes via A's simulator ack",s2==200 and st.get("status") in("completed","succeeded","accepted"),st.get("status") if s2==200 else st)
    acks=[json.loads(p) for tp,p in seen if tp.endswith("actuator-home-fan/acks")];check("A ack on broker",bool(acks),acks[-1] if acks else "")
s,tp=call("GET","/backend/api/v1/networks/smart-home/topology");check("D->A topology",s==200 and tp["nodes"],len(tp["nodes"]) if s==200 else tp)
s,tk=call("POST","/backend/api/v1/ai/tasks",{"algorithm_name":"object_detection","camera_id":"camera-demo-01","scenario_id":"smart-home"});time.sleep(1)
s2,tr=call("GET","/backend/api/v1/ai/tasks/"+tk["task_id"]) if s==202 else (0,tk);check("D->A AI task succeeds",s2==200 and tr["state"]=="succeeded",tr.get("result") if s2==200 else tr)
# A adopts the Unity twin index: same device IDs everywhere, commands via A reach Unity
s,ad=call("GET","/backend/api/v1/devices");tw={d["device_id"] for d in ad["items"] if d.get("source")=="unity-twin"} if s==200 else set()
check("A adopts Unity devices (same IDs)","signal-intersection-01" in tw and "alarm-entrance-01" in tw,len(tw))
s,cmd=call("POST","/backend/api/v1/devices/signal-intersection-01/commands",{"action":"all_red","parameters":{},"requested_by":"cross-test"});time.sleep(2)
s2,st=call("GET","/backend/api/v1/devices/commands/"+cmd["command_id"]) if s==200 else (0,cmd)
check("D->A->C command executed and acked by Unity",s2==200 and st.get("status")=="completed" and "event_id" in st,st.get("message") if s2==200 else st)
# D->C (bridge)
s,sc=call("GET","/twin-bridge/scenes/smart-traffic");check("D->C traffic scene online",s==200 and sc["online"],f'{sum(d["online"] for d in sc["devices"])}/{len(sc["devices"])} online' if s==200 else sc)
s,hm=call("GET","/twin-bridge/scenes/smart-home");print("D->C home scene (online only while Unity plays Home):",s==200 and hm["online"])
# C->B: live Unity camera detections into B
cams=[cm for cm in (sc.get("cameras",[]) if isinstance(sc,dict) else []) if cm.get("objects")]
print("traffic cameras with objects:",[(cm["device_id"],len(cm["objects"])) for cm in cams])
check("C camera detections present",bool(cams))
# A must not answer commands for Unity devices, even with scenario_id set
seen.clear();c.subscribe("platform/v1/smart-traffic/devices/+/acks",1);time.sleep(.5)
dev=next(d for d in sc["devices"] if d["online"]) if isinstance(sc,dict) and sc["online"] else None
if dev:
    import uuid,datetime as dt;cid=str(uuid.uuid4());now=dt.datetime.now(dt.timezone.utc)
    c.publish(f"platform/v1/smart-traffic/devices/{dev['device_id']}/commands",json.dumps({"schema_version":"1.0","command_id":cid,"device_id":dev["device_id"],"scenario_id":"smart-traffic","issued_at":now.isoformat().replace("+00:00","Z"),"expires_at":(now+dt.timedelta(seconds=30)).isoformat().replace("+00:00","Z"),"action":"no_such_action_xtest","parameters":{},"simulation":True}),qos=1);time.sleep(2)
    acks=[json.loads(p) for tp,p in seen if tp.endswith("/acks") and json.loads(p).get("command_id")==cid]
    check("A stays silent on Unity device commands (only Unity acks)",acks and not any("INVALID_COMMAND" in json.dumps(a) for a in acks),[(a.get("status"),a.get("message"),"event_id" in a) for a in acks])
for cm in cams[:2]:
    objs=[{k:o[k] for k in("object_id","label","x","y","width","height")} for o in cm["objects"] if o["width"]>0 and o["height"]>0 and o["x"]>=0 and o["y"]>=0]
    body={"camera_id":cm["device_id"],"frame_id":cm.get("frame_id","f1"),"image_width":cm.get("width",640),"image_height":cm.get("height",360),"objects":objs}
    for algo in("vehicle-detection","pedestrian-detection","traffic-sign-recognition"):
        s,r=call("POST","/ai-engine/v1/inference/"+algo,body);check(f"C->B {algo} on {cm['device_id']} ({len(objs)} objs)",s==200,{k:r[k] for k in("target_count","message")} if s==200 else r)
c.loop_stop()
print(f"\n{len(ok)} pass, {len(bad)} fail:",bad)
raise SystemExit(1 if bad else 0)
