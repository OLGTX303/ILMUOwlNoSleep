"""Contract fixture tests: no actual Unity or production broker required."""
import unittest, json, time
from unittest.mock import patch
from types import SimpleNamespace
from fastapi import HTTPException
import app as bridge

S="smart-parking"
D="actuator-gate-01"
TOPIC=f"platform/v1/{S}/devices/{D}"
class ContractTests(unittest.TestCase):
    def setUp(self):
        for d in (bridge.indexes,bridge.states,bridge.telemetry,bridge.cameras,bridge.commands): d.clear()
        bridge.connected=True
        bridge.ingest(f"platform/v1/{S}/twin/index",{"scenario_id":S,"simulation":True,"devices":[{"device_id":D,"name":"Gate fixture","actions":[{"name":"open","parameters":{"type":"object","properties":{}}},{"name":"set_position","parameters":{"type":"object","properties":{"position":{"type":"number","minimum":0,"maximum":100}},"required":["position"]}}],"state":{"arm_angle":0}}]},True)
        bridge.ingest(TOPIC+"/state",{"device_id":D,"scenario_id":S,"simulation":True,"online":True,"state":{"arm_angle":0}},True)
    def reading(self,retained=False):
        bridge.ingest(TOPIC+"/telemetry",{"device_id":D,"scenario_id":S,"simulation":True,"readings":{"arm_angle":{"value":0,"unit":"deg"}}},retained)
    def test_retained_state_not_online(self):
        self.reading(True)
        self.assertFalse(bridge.snapshot(S)["online"])
        with self.assertRaises(HTTPException) as e: bridge.command(S,bridge.Control(device_id=D,action="open"))
        self.assertEqual(e.exception.status_code,409)
    def test_live_telemetry_and_stale(self):
        self.reading()
        self.assertTrue(bridge.snapshot(S)["online"])
        bridge.telemetry[(S,D)]=(time.monotonic()-20,bridge.telemetry[(S,D)][1])
        self.assertFalse(bridge.snapshot(S)["online"])
    def test_state_offline(self):
        self.reading()
        bridge.ingest(TOPIC+"/state",{"device_id":D,"scenario_id":S,"simulation":True,"online":False,"state":{}},True)
        self.assertFalse(bridge.snapshot(S)["online"])
    def test_validate_and_ack(self):
        self.reading()
        with patch.object(bridge.client,"publish",return_value=SimpleNamespace(rc=0)) as publish:
            with self.assertRaises(HTTPException): bridge.command(S,bridge.Control(device_id=D,action="bad"))
            with self.assertRaises(HTTPException): bridge.command(S,bridge.Control(device_id=D,action="set_position",parameters={"position":101}))
            self.assertFalse(publish.called)
            r=bridge.command(S,bridge.Control(device_id=D,action="open"))
            cid=r["command_id"]
            args=publish.call_args.args
            self.assertEqual(args[0],TOPIC+"/commands")
            self.assertEqual(json.loads(args[1])["command_id"],cid)
            self.assertFalse(publish.call_args.kwargs["retain"])
            with self.assertRaises(HTTPException): bridge.command(S,bridge.Control(device_id=D,action="open"))
            bridge.ingest(TOPIC+"/acks",{"device_id":D,"command_id":cid,"status":"accepted"})
            self.assertEqual(bridge.get_command(cid)["status"],"accepted")
            bridge.ingest(TOPIC+"/acks",{"device_id":D,"command_id":cid,"status":"completed"})
            self.assertEqual(bridge.get_command(cid)["status"],"completed")
    def test_scene_isolation(self):
        self.reading()
        self.assertEqual(bridge.snapshot("smart-home")["devices"],[])
if __name__=="__main__":unittest.main(verbosity=2)
