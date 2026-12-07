import {lazy,Suspense,useState} from 'react';
import SignIn from './components/SignIn';
import {auth} from './api/client';
import {Navigate,Route,Routes} from 'react-router-dom';
import Layout from './components/layout';
import Dashboard from './pages/Dashboard';
import Resources from './pages/Resources';
import TaskMonitor from './pages/TaskMonitor';
import DigitalTwin from './pages/DigitalTwin';
import Devices from './pages/Devices';
import NetworkTopology from './pages/NetworkTopology';
import AIInference from './pages/AIInference';
const ScadaStudio=lazy(()=>import('./pages/ScadaStudio'));
import {SettingsPage} from './pages/Modules';
export default function App(){const [mode,setMode]=useState(auth.mode());if(!mode)return <SignIn onDone={setMode}/>;return <Routes><Route element={<Layout/>}><Route index element={<Dashboard/>}/><Route path="devices" element={<Devices/>}/><Route path="network" element={<NetworkTopology/>}/><Route path="inference" element={<AIInference/>}/><Route path="scada" element={<Suspense fallback={<div className="page"><p className="footnote">Loading workflow studio...</p></div>}><ScadaStudio/></Suspense>}/><Route path="twin" element={<DigitalTwin/>}/><Route path="twin/:scenarioId" element={<DigitalTwin/>}/><Route path="resources" element={<Resources/>}/><Route path="tasks" element={<TaskMonitor/>}/><Route path="settings" element={<SettingsPage/>}/><Route path="*" element={<Navigate to="/" replace/>}/></Route></Routes>}