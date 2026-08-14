const WS = require('C:/Users/Boaz/cars project/Library/PackageCache/com.gamelovers.mcp-unity@c523d75b086d/Server~/node_modules/ws');
const crypto = require('crypto');
const sleep = (ms) => new Promise(r => setTimeout(r, ms));
function open() { return new Promise((res, rej) => { const ws = new WS('ws://localhost:8090/McpUnity', { headers: { 'X-Client-Name': 'Cursor Grid' } }); const t = setTimeout(() => { try { ws.close(); } catch {} rej(new Error('connect timeout')); }, 15000); ws.on('open', () => { clearTimeout(t); res(ws); }); ws.on('error', e => { clearTimeout(t); rej(e); }); }); }
function call(ws, method, params, timeoutMs) { return new Promise((resolve, reject) => { const id = crypto.randomUUID(); const t = setTimeout(() => { ws.off('message', h); reject(new Error('timeout: ' + method)); }, timeoutMs); function h(d) { let m; try { m = JSON.parse(d.toString()); } catch { return; } if (m.id !== id) return; clearTimeout(t); ws.off('message', h); resolve(m); } ws.on('message', h); ws.send(JSON.stringify({ method, params, id })); }); }
async function reconnect(overallMs) { const dl = Date.now() + overallMs; while (Date.now() < dl) { try { const ws = await open(); await call(ws, 'get_scene_info', {}, 30000); return ws; } catch { await sleep(3000); } } throw new Error('no bridge'); }
(async () => {
  let ws;
  try {
    ws = await reconnect(90000);
    console.log('BRIDGE ALIVE');
    try { await call(ws, 'recompile_scripts', { returnWithLogs: false }, 90000); } catch (e) { console.log('recompile via reload (' + e.message + ')'); }
    try { ws.close(); } catch {}
    await sleep(5000);
    ws = await reconnect(120000);
    console.log('RECONNECTED');
    await sleep(3000); // let menu items register

    const r = await call(ws, 'execute_menu_item', { menuPath: 'Tools/RacingProject/Apply Ground Grid' }, 60000);
    console.log('MENU_RESULT:', JSON.stringify(r.result || r).slice(0, 300));
    await sleep(2000);

    const g = await call(ws, 'get_gameobject', { idOrName: 'Ground', maxDepth: 0, includeComponents: true, includeComponentProperties: true }, 45000);
    const mr = g.result.gameObject.components.find(c => c.type === 'MeshRenderer');
    const matName = mr && mr.properties ? (mr.properties.sharedMaterial || mr.properties.material) : null;
    console.log('GROUND_MATERIAL:', JSON.stringify(matName));
    console.log('DONE');
    try { ws.close(); } catch {}
    process.exit(0);
  } catch (e) { console.error('FAILED:', e.message); try { if (ws) ws.close(); } catch {} process.exit(1); }
})();
