'use strict';
const $ = id => document.getElementById(id);
const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({
  '&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;', "'":'&#39;'
})[c]);
const icon = name => `<svg aria-hidden="true" class="icon"><use href="/icons.svg#${name}"></use></svg>`;
const round = (name,color='') => `<span class="round ${color}">${icon(name)}</span>`;
const note = (message,kind='',image='guide') => `<div class="note ${kind}">${icon(image)}<div>${message}</div></div>`;
const button = (label,action,image='',style='',value='',disabled=false) =>
  `<button type="button" class="btn ${style}" data-action="${action}" data-value="${esc(value)}" ${disabled?'disabled':''}>${image?icon(image):''}${esc(label)}</button>`;
const plain = (label,action,image='',value='',color='') =>
  `<button type="button" class="text-btn ${color}" data-action="${action}" data-value="${esc(value)}">${image?icon(image):''}${esc(label)}</button>`;
const iconButton = (label,action,image) =>
  `<button type="button" class="icon-btn" aria-label="${label}" title="${label}" data-action="${action}">${icon(image)}</button>`;
const box = (title,image,html,action='') =>
  `<section class="box"><div class="head"><h3>${icon(image)}${title}</h3>${action}</div>${html}</section>`;
const badge = (label,kind='') => `<span class="badge ${kind}">${esc(label)}</span>`;
const field = (label,name,value='',more='',type='text') =>
  `<label>${label}<input type="${type}" name="${name}" value="${esc(value)}" ${more}></label>`;
const select = (label,name,values,current) => `<label>${label}<select name="${name}">${values.map(([k,v])=>
  `<option value="${esc(k)}" ${String(k)===String(current)?'selected':''}>${esc(v)}</option>`).join('')}</select></label>`;
const submit = (label='保存设置')=>`<div class="actions end">${plain('取消','close')}<button class="btn primary" type="submit">${esc(label)}</button></div>`;
const dialogForm = (id,html,label) => `<form class="stack" data-form="${id}">${html}${submit(label)}</form>`;
const fmt = (d,withDate=false) => new Date(d).toLocaleString('zh-CN',{...(withDate?{month:'numeric',day:'numeric'}:{}),hour:'2-digit',minute:'2-digit',hour12:false});
const amount = n => Number(n||0).toLocaleString('zh-CN');
const size = n => n>1048576?(n/1048576).toFixed(1)+' MiB':Math.max(1,Math.round(n/1024))+' KiB';
const seasons = {spring:'春',summer:'夏',fall:'秋',winter:'冬'};
const farmTypes = {Standard:'标准农场',Riverland:'河边农场',Forest:'森林农场',Hilltop:'山顶农场',Wilderness:'荒野农场',FourCorners:'四角农场',Beach:'海滩农场',Meadowlands:'草原农场',Imported:'导入的农场'};
const roles = {owner:'所有者',manager:'值班管理员',player:'联机玩家',viewer:'只读成员'};
const tabs = [['home','home','农场总览','总览'],['saves','chest','存档与备份','存档'],['friends','people','联机与好友','联机'],['mods','box','托管扩展','扩展'],['settings','gear','服务器设置','设置']];
const currentDate = s => s?.day?`第 ${s.year} 年 · ${seasons[s.season]||''} ${s.day} 日`:'首次加入后生成';
const gameTime = t => t ? String(Math.floor(t/100)).padStart(2,'0')+':'+String(t%100).padStart(2,'0'):'—';
const mode = f => f.mode==='pause'?'无人时暂停':'空服后退出';
const state = {data:null,id:localStorage.getItem('farm')||'',tab:'home',preview:null,backups:null,backupGroup:'current',backupError:false,checkedAt:0,lastDigest:'',busy:false,serial:0};
const user = () => state.data.user;
const owner = () => user().role==='owner';
const canStart = () => ['owner','manager'].includes(user().role);
const farm = () => state.data?.farms.find(f=>f.id===state.id);
const farmAPI = (action,id=state.id) => '/api/farms/'+id+'/'+action;
const routeUp = f => !!(f.public && f.running && f.gateReady && (state.data.onlinePorts||[]).includes(f.public));
const sourceNames = f => (f.save.players||[]).slice(f.ownerSeat?0:1);
const online = f => f.live.players||0;
const seats = f => {
  const occupied=f.save.occupied||0, reserved=f.ownerSeat?1:0;
  const cabins=f.live.cabins||(f.save.digest?f.save.cabins:f.cabins)||0;
  const total=Math.min(7,cabins+reserved);
  return {cabins, occupied, total, free:Math.max(0,total-Math.max(occupied+reserved,online(f))),
    planned:Math.max(cabins,f.extra), cap:7-reserved};
};
function phase(f){
  if(f.live.alert) return ['需要检查','warning'];
  if(!f.running) return ['已停服',''];
  if(f.live.phase==='stopping')return ['正在停服','warning'];
  if(f.live.phase==='loading')return ['农场加载中','warning'];
  if(online(f))return ['正在游玩','online'];
  if(f.live.peers)return ['玩家连接中','warning'];
  if(f.live.paused)return ['无人在线 · 已暂停','blue'];
  return ['等待玩家加入','online'];
}
function chip(f){
  const [name,style]=phase(f);
  return `<span class="chip ${style}"><i class="dot"></i>${esc(name)}</span>`;
}
function shownAddress(f,outside=false){
  return outside?state.data.publicIP+':'+f.public:f.launcher?location.host:state.data.address+':'+f.port;
}
const address = value => `<div class="address-field"><b class="mono">${esc(value)}</b>${button('复制','copy','copy','small',value)}</div>`;
const profiles = f => sourceNames(f).length?`<div class="profile-list">${sourceNames(f).map((s,i)=>
  `<span class="profile ${f.ownerSeat&&!i?'owner':''}">${icon(f.ownerSeat&&!i?'home':'cabin')}${esc(s)}${f.ownerSeat&&!i?' · 原房主':''}</span>`).join('')}</div>`:
  '<p class="sub">第一次加入后可以创建自己的角色。</p>';
const timeline = f => f.activity?.length ? `<div class="timeline">${f.activity.map(e=>`<div><time title="${fmt(e.at,true)}">${fmt(e.at)}</time><span>${esc(e.message)}</span></div>`).join('')}</div>` : '<p class="sub">这里会显示本次启动以来的动态。</p>';
function statusButton(f){
  if(!canStart())return '';
  if(!f.running)return button('开启服务器','start','enter','primary');
  return button('停服','stop','power','', '',!!stopReason(f));
}
function metadata(s){
  return `<div class="metadata">${[['农场',s.farm||'未命名'],['日期',currentDate(s)],['原房主',s.owner],['金币',amount(s.money)+' G'],['存档角色',(s.players||[]).join('、')],['小屋',s.cabins+' 间，已住 '+s.occupied+' 间']].map(([k,v])=>`<div><span class="fine">${k}</span><strong>${esc(v)}</strong></div>`).join('')}</div>`;
}
const linkDownload=(key,label)=>`<a class="btn small" href="${farmAPI('download')}?key=${encodeURIComponent(key)}" download>${icon('download')}${label}</a>`;
const heading=(title,desc,tools='')=>`<div class="section"><div><h2>${title}</h2><p class="sub">${desc}</p></div>${tools}</div>`;
const actions=(...buttons)=>`<div class="actions">${buttons.join('')}</div>`;
const picture='<img class="scenery" src="/farm.svg" alt="">';
function entry(symbol,title,body,tools='',color=''){
  return `<div class="entry">${round(symbol,color)}<div class="value"><b>${title}</b><p class="fine">${body}</p></div>${tools}</div>`;
}
function choice(symbol,title,text,action,tone=''){
  return `<button type="button" class="choice" data-action="${action}">${round(symbol,tone)}<h3>${title}</h3><p class="sub">${text}</p>${icon('right')}</button>`;
}
const choices=()=>`<div class="pick-grid">${choice('upload','导入已有存档','带着原来的角色、物品和进度继续玩。','import','green')}${choice('leaf','新建农场','选一张地图，系统自动分配端口。','new','gold')}</div>`;
function empty(){
  return `<section class="hero">${picture}<div class="hero-copy"><span class="flag">${icon('leaf')}原版多人托管</span><h2>大家的农场</h2></div></section>
  <section class="box intro stack"><div><h2>${owner()?'从哪儿开始？':'还没有农场'}</h2><p class="sub">${owner()?'选一个入口，面板会分配游戏端口并开服。':'请联系面板所有者创建服务器。'}</p></div>
  ${owner()?choices():''}${owner()&&state.data.archived?.length?plain('找回已归档的农场','archives','history'):''}
  ${owner()?`<div class="part spread"><b>开服以后</b>${plain('看加入步骤','guide','book')}</div>
    <ol class="steps welcome-steps"><li>点「邀请朋友」，把游戏地址发给朋友。</li><li>在原版合作菜单按 IP 加入，选自己的角色。</li><li>睡到第二天，等总览显示「已备份」再退出。</li></ol>`:''}</section>`;
}
function stopReason(f){
  if(!f.running||!canStart())return '';
  if(f.live.backupError)return '备份还没成功，请等重试完成。';
  if(f.live.phase==='stopping')return '正在关闭游戏入口，请稍等。';
  if(f.live.phase==='loading')return '正在加载农场，读档完成后再停服。';
  if(online(f))return '还有 '+online(f)+' 人在玩。请先让大家过夜，看到次日早晨再退出。';
  if(f.live.peers)return '玩家还在连接，请等连接结束再停服。';
  return f.protected?'正在核对游戏状态，暂时不能停服。':'';
}
function seatGuide(f){
  const cap=seats(f), added=cap.planned-cap.cabins;
  const parts=[];
  if(f.ownerSeat)parts.push(['home','主屋','owner']);
  for(let i=0;i<cap.total-Number(!!f.ownerSeat);i++){
    if(i<cap.occupied)parts.push(['cabin','已入住','taken']);
    else if(i<cap.total-Number(!!f.ownerSeat)-cap.free)parts.push(['user','使用中','taken']);
    else parts.push(['cabin','空小屋','free']);
  }
  for(let i=0;i<added;i++)parts.push(['add','待建','planned']);
  const hint=added?'计划新增 '+added+' 间。开服后等玩家进入，再一起过夜保存。':
    cap.free?'预计还能建 '+cap.free+' 个角色。新人请选择空小屋，过夜后保留角色。':
    cap.total===7?'已达 7 人上限。老玩家可以继续使用自己的角色。':
    '没有空小屋。角色下线后仍保留自己的房间。';
  return `<div class="berths">${parts.map(([ic,t,kind])=>`<span class="berth ${kind}">${icon(ic)}${t}</span>`).join('')}</div>
    <p class="sub">${hint}</p>`;
}
const localFeed=f=>f.pack?.url?.startsWith(location.origin+'/api/client-packs/');
const localHelp=f=>f.launcher?'在 Stardew Unified 的「联机大厅 → 私人托管」输入面板地址，核对证书并登录。':'和主机连同一个网络，在原版合作菜单中按 IP 加入。';
function inviteText(f,remote){
  if(remote&&localFeed(f))throw new Error('本机包仅供局域网下载。外地朋友需要可访问的 HTTPS 模组目录。');
  if(f.launcher&&!remote)return ['使用 Stardew Unified → 联机大厅 → 私人托管。','服务器 '+location.host,'登录后选择 '+f.label,'首次连接请另行核对管理员提供的证书指纹。'].join('\n');
  if(f.pack && remote)return JSON.stringify({host:shownAddress(f,true),url:f.pack.url,pin:f.pack.pin,requiredHash:f.pack.requiredHash});
  const cap=seats(f);
  const role=cap.free?'新玩家选空小屋，老玩家选自己的角色。':
    cap.planned>cap.cabins?'小屋待扩建。新玩家请先等管理员确认空位。':'这座农场暂时没有新角色空位，请选自己的角色。';
  return [`一起玩《星露谷物语》 · ${f.label}`,remote?'外地加入':'同一局域网加入',shownAddress(f,remote),
    '打开原版 1.6.15，选合作模式 → 加入 → 通过 IP 地址加入。',
    remote?'第一次连接请先告诉我，等我确认你的公网地址后再连一次。':'',role,'退出前记得睡到第二天。'].filter(Boolean).join('\n');
}
function invitation(f,remote){
  if(remote&&(!routeUp(f)||localFeed(f)))remote=false;
  const text=inviteText(f,remote);
  dialog('邀请朋友',`<p class="sub">选好朋友所在的网络，复制下方邀请发给对方。</p>
    <div class="segmented" role="group" aria-label="朋友在哪里">
      <button data-action="invite" data-value="lan" aria-pressed="${!remote}">${icon('home')}同一网络</button>
      <button data-action="invite" data-value="wan" aria-pressed="${remote}" ${routeUp(f)&&!localFeed(f)?'':'disabled'}>${icon('globe')}外地朋友</button>
    </div>
    ${localFeed(f)?note('此整合包由本机面板提供，只能在家庭网络登录下载。请勿将面板直接转发到公网。','','shield'):!routeUp(f)?note(f.public?'公网入口还未注册成功。确认线路后再邀请外地朋友。':'当前只能在局域网加入。邀请外地朋友前需先开通国内线路。','','globe'):''}
    <label>准备发给朋友的内容<textarea id="invite-message" readonly rows="7">${esc(text)}</textarea></label>
    ${actions(button('复制邀请','copy-invite','copy','primary'),plain('联机设置','goto','right','friends'))}`);
}
function savedCopy(f){
  const b=(state.backups||[]).find(b=>!b.previous&&b.valid&&b.save.digest===f.save.digest);
  if(!f.save.digest)return ['等待存档','首位玩家进场后，游戏会创建存档。'];
  if(f.live.backupError)return ['需要检查','请先检查过夜备份，暂时不要停服。'];
  if(state.backupError)return ['暂未核实','读取备份列表失败，请在存档页刷新。'];
  if(!state.backups)return ['核对中','正在核对过夜备份。'];
  return b?['已备份','主存档与这份过夜备份一致。',b]:['待核对','未找到和当前进度一致的备份，请在存档页核对。'];
}
function engineStatus(f){
  const t=f.live,reason=stopReason(f);
  const rows=[
    ['服务器',phase(f)[0]],
    ['游戏时间',t.time&&f.running?gameTime(t.time):'尚未开局'],
    ['正在游玩',online(f)+' / '+seats(f).total+' 人'],
    ['游戏进程',f.running&&t.memoryKiB?Math.round(t.memoryKiB/1024)+' MiB':'未加载'],
    ['最后存档',f.save.day?currentDate(f.save):'等待首次保存'],
    ['无人时',f.mode==='pause'?'暂停游戏':f.idle+' 秒后退出']
  ];
  dialog('运行状态',`<div class="metadata">${rows.map(([k,v])=>`<div><span class="fine">${k}</span><strong>${esc(v)}</strong></div>`).join('')}</div>
    ${note(reason||'当天进度只留在运行中的游戏里。重启前请先过夜，等备份完成再停服。','','clock')}
    ${actions(plain('查看设置','goto','gear','settings'),plain('查看存档','goto','chest','saves'))}`);
}
function overview(f){
  const s=f.save, cap=seats(f), reason=stopReason(f);
  const [verified,detail,backup]=savedCopy(f);
  const available=f.running&&!f.live.alert&&f.live.phase!=='stopping';
  const season=Object.hasOwn(seasons,s.season)?s.season:'spring';
  const controls=available?button('邀请朋友','invite','people','gold','lan'):'';
  const hero=`<section class="hero season-${season}"><img class="scenery" src="/farm.svg#${season}" alt="">
    <div class="hero-copy">${chip(f)}<h2 title="${esc(f.label)}">${esc(f.label)}</h2>
    <span class="flag">${icon('calendar')}${s.day?currentDate(s):farmTypes[f.layout]||'新农场'}</span></div>
    <div class="hero-action">${controls}${statusButton(f)}</div></section>`;
  const stat=(img,tone,label,text,target)=>`<button type="button" class="box stat" data-action="${target==='status'?'status':'goto'}" data-value="${target}">${round(img,tone)}<span><small>${label}</small><strong>${text}</strong></span>${icon('right')}</button>`;
  const stats=`<div class="stats">${stat('people','green','在线玩家',online(f)+' / '+cap.total+' 人','friends')}${stat('clock','blue','游戏时间',f.running&&f.live.time?gameTime(f.live.time):f.running?'等待进场':'已停服','status')}${stat('coin','gold','存档金币',s.day?amount(s.money)+' G':'—','saves')}${stat('chest','rose','过夜备份',verified,'saves')}</div>`;
  const pending=owner()?f.requests?.length||0:0;
  const prompts=(reason?note(reason,f.live.backupError?'warning':'','clock'):'')+
    (pending?`<div class="pending-bar">${icon('people')}<b>有 ${pending} 个公网地址待确认</b>${button('去核对','pending','right','small')}</div>`:'');
  const invite=box('联机地址','link',`<div class="stack tight">
    <div class="spread"><b>在家里玩</b>${badge(f.running?'局域网':'入口未开',f.running?'blue':'')}</div>${address(shownAddress(f))}
    ${f.public?`<div class="spread"><b>外地朋友</b>${badge(routeUp(f)?'国内线路已注册':'未连接',routeUp(f)?'online':'')}</div>${address(shownAddress(f,true))}
      <p class="fine">首次连接需要确认公网来源。${f.domain?'子域名见联机设置。':''}</p>`:
      '<p class="sub">'+localHelp(f)+'</p>'}
    ${actions(plain('加入教程','guide','book'),plain('联机设置','goto','right','friends'))}</div>`);
  const players=box('角色与小屋','cabin',`<div class="stack tight">${profiles(f)}${seatGuide(f)}
    ${owner()&&cap.free===0&&cap.planned===cap.cabins&&cap.planned<cap.cap?plain('给新玩家加一间小屋','seat','add'):''}</div>`,badge(cap.free+' 间可选',cap.free?'online':''));
  const activity=box('近期动态','clock',timeline(f),badge('本次启动'));
  const save=box('存档与备份','chest',`<div class="stack tight">
    <div class="save-stamp">${round('calendar',backup?'green':'gold')}<div><b>${s.day?currentDate(s):'等待首次保存'}</b><p class="fine">${detail}</p></div></div>
    <p class="sub">${f.mode==='pause'?'空服时暂停。停机前请先过夜，保住今天的进度。':'空服 '+f.idle+' 秒后退出，下次从过夜存档继续。'}</p>
    ${actions(backup&&owner()?linkDownload(backup.key,'下载这份备份'):'',plain('查看全部','goto','right','saves'))}</div>`,badge(mode(f),'blue'));
  const memory=f.live.memoryKiB?Math.round(f.live.memoryKiB/1024)+' MiB':'';
  const running=`<div class="engine-info">${icon('leaf')}<span>${!f.running?'入口已关闭':memory?'游戏进程占用 '+memory:f.live.phase==='listening'?'有人加入时才加载游戏':phase(f)[0]}</span>${plain('刷新状态','refresh','history')}</div>`;
  return hero+stats+prompts+`<div class="columns"><div class="stack">${invite}${players}</div><div class="stack">${save}${activity}</div></div>`+running;
}
function saves(f){
  const s=f.save;
  const header=heading('农场存档','每次原版过夜后备份，当前进度保留最近 14 份。',owner()?button('导入另一座农场','import','upload','small'):'');
  const current=box('最近一次保存','leaf',!s.digest?'<p class="sub">还没有存档，首次加入后会生成。</p>':`<div class="stack">${metadata(s)}
    <details><summary>主存档校验值</summary><div class="hash">SHA-256 · ${esc(s.digest)}</div></details>
    ${owner()?actions(!f.running?linkDownload('export','导出原版存档'):'',f.source?linkDownload('original','下载导入原件'):''):''}
    ${f.running&&owner()?note('在线时可以直接下载过夜备份。需要重新导出当前原版存档时，请先让玩家过夜、离开并停服。'):''}</div>`);
  const recovery=box('恢复进度','history',`<div class="stack tight"><p class="sub">选择下面的日期或让引擎自动查找有效备份。系统会核对农场和原房主编号，在新目录载入，切换前的备份仍可使用。</p>
    ${owner()?actions(button('找回最近有效存档','restore','history','small','recover',f.running||!s.digest),f.source?button('恢复上传原件','restore','chest','small','original',f.running):''):''}
    ${f.running&&owner()?'<p class="fine">先停服，就能恢复。</p>':''}</div>`);
  const row=b=>`<div class="data-line"><div><b>${b.valid?currentDate(b.save):'校验未通过'}</b><div class="fine">${fmt(b.when,true)} · ${size(b.size)}</div></div>
    <div>${b.valid?badge(amount(b.save.money)+' G','online'):badge('不可恢复','warning')} <span class="hash">${esc(b.save.digest?.slice(0,10))}</span></div>
    <div class="actions">${b.valid&&owner()?linkDownload(b.key,'下载')+button('恢复','restore','history','small',b.key,f.running):''}</div></div>`;
  let body=state.backupError?note('备份列表暂时没有加载，请点刷新。','warning'):'<p class="sub">正在核对备份…</p>';
  if(state.backups){
    const groups=[
      ['current','当前进度',state.backups.filter(b=>!b.previous)],
      ['previous','切换前',state.backups.filter(b=>b.previous)],
      ['issues','需检查',state.backups.filter(b=>!b.valid)]
    ];
    const selected=groups.find(g=>g[0]===state.backupGroup)||groups[0];
    const controls=`<div class="segmented filters" role="group" aria-label="筛选备份">${groups.map(([key,name,rows])=>
      `<button data-action="filter" data-value="${key}" aria-pressed="${key===selected[0]}">${name} <span>${rows.length}</span></button>`).join('')}</div>`;
    const emptyGroup={current:'当前还没有过夜备份。',previous:'这座农场还没有切换前的备份。',issues:'列表里的备份都通过了检查。'};
    body=controls+(selected[2].map(row).join('')||`<div class="empty">${emptyGroup[selected[0]]}</div>`);
  }
  return header+`<div class="columns">${current}${recovery}</div>`+box('过夜备份','chest',body,plain('刷新','refresh-backups','history'));
}
function friends(f){
  const cap=seats(f);
  const header=heading('联机与好友',f.launcher?'Stardew Unified · 联机大厅 → 私人托管':'原版 1.6.15 · 合作模式 → 加入 → 通过 IP 地址加入',button('加入教程','guide','book','small'));
  const local=box('同一家庭网络','home',`<div class="stack tight">${address(shownAddress(f))}<p class="sub">${localHelp(f)}</p></div>`,badge(f.running?'入口已开':'已停服',f.running?'online':''));
  const wan=box('国内公网','globe',`<div class="stack tight">
    ${f.public?address(shownAddress(f,true))+(f.domain?address(f.domain+':'+f.public):'')+
      '<p class="sub">使用现有国内 FRP。若设备开启了代理或域名解析异常，优先用数字 IP 并选择直连。</p>':
      `<p class="sub">${state.data.routes?.length?'开启后只允许已批准的外网地址进入。局域网仍可使用。':'主机尚未配置国内 FRP，局域网可独立使用。'}</p>`}
    ${owner()&&state.data.routes?.length?actions(plain(f.public?'管理公网与域名':'开启国内线路','route','gear')):''}</div>`,badge(routeUp(f)?'已注册':f.public?'未连接':'未开启',routeUp(f)?'online':''));
  const seatsBox=box('玩家席位','cabin',`<div class="stack tight">${profiles(f)}<p class="sub">${f.ownerSeat?'主屋原房主 + ':''}${cap.cabins} 间小屋，共 ${cap.total} 席。</p>${seatGuide(f)}
    ${owner()&&cap.planned<cap.cap?actions(button('增加一间小屋','seat','add','small')):''}
    <p class="fine">小屋属于角色，玩家离线不会腾出位置。新朋友只选空小屋，建好角色后请过夜保存。每座农场最多 7 人。</p></div>`);
  let list='';
  if(owner()){
    const pending=(f.requests||[]).map(r=>entry('clock',esc(r.ip),'最近尝试 '+fmt(r.at),button('确认来源','approve','','small',r.ip),'gold')).join('');
    const names=Object.entries(f.friends||{}).map(([ip,n])=>entry('shield',esc(n),esc(ip),plain('移除','remove-friend','close',ip,'red'),'green')).join('');
    list=box('公网好友名单','shield',`<div id="friend-list" class="stack tight">
      ${note('原版允许选择离线角色。一个外网 IP 可能对应多台设备，请先向朋友核对地址，只放行信任的人。','warning','lock')}
      ${pending?`<h4>等待确认</h4><div>${pending}</div>`:''}
      <div>${names||'<div class="empty">还没有已批准的地址</div>'}</div>
      <p class="fine">朋友可以先尝试连接一次。核对上方的申请，批准后让朋友重新加入。公网 IP 变化时需要重新确认。</p>
      </div>`,button('添加好友','friend','add','small'));
  }
  return header+`<div class="columns even"><div class="stack">${local}${wan}${seatsBox}</div><div class="stack">${list||note('外网地址由面板所有者管理。')}${box('从游戏加入','book',guideSteps())}</div></div>`;
}
function clientPack(f){
  const pack=f.pack;
  const blurb=pack?'通过启动器校验并同步。首次加入请核对签名指纹。':f.launcher?'局域网玩家需登录面板账号。当前无需下载额外模组。':'原版客户端可直连。启用签名包后，局域网玩家需通过启动器登录。';
  return box('客户端模组','box',`<div class="stack tight"><p>${blurb}</p>`+
    (pack?`<div class="wrap"><b>${esc(pack.url)}</b><p class="hash">SHA-256 · ${esc(pack.requiredHash)}</p></div>`:'')+
    (owner()?(f.running?note('停服后可以更换整合包或调整加入方式。','','gear'):actions(plain('设置加入方式和模组包','client-pack','gear'))):'')+
    '</div>',badge(pack?'自动同步':f.launcher?'账号加入':'原版加入'));
}
async function packDialog(f){
  const packs=await api('/api/client-packs');
  if(state.id!==f.id)return;
  const p=f.pack||{};
  const local=packs.find(x=>x.feed.url===p.url&&x.feed.pin===p.pin&&x.feed.requiredHash===p.requiredHash);
  const options=[['vanilla','原版直连'],['account','启动器登录'],...packs.map(x=>['local-'+x.name,'本机 · '+x.name+' · '+x.count+' 个模组']),['pack','自定义 HTTPS 整合包']];

  dialog('启动器和签名模组',dialogForm('client-pack',
    select('局域网加入方式','mode',options,local?'local-'+local.name:f.pack?'pack':f.launcher?'account':'vanilla')+
    note('把发布工具生成的签名包放在面板数据目录的 client-packs 子目录里。选择本机包后无需另外搭建下载网站。','','box')+
    '<div class="stack" data-feed-fields>'+
    field('HTTPS 模组目录','url',p.url||'','placeholder="https://mods.example.org/spring/" maxlength="1800"')+
    field('签名公钥指纹','pin',p.pin||'','maxlength="64"')+
    field('manifest.json 的 SHA-256','hash',p.requiredHash||'','maxlength="64"')+
    '</div>'+note('请核对公钥指纹，不要粘贴私钥。外网直连的原版协议无法证明玩家运行了哪些模组。','warning','shield'),
    '保存配置'));
  const form=document.querySelector('form[data-form="client-pack"]');
  const refresh=()=>{
    const mode=form.elements.mode.value, selected=packs.find(x=>'local-'+x.name===mode)?.feed;
    form.querySelector('[data-feed-fields]').hidden=!selected&&mode!=='pack';
    for(const [key,value] of [['url','url'],['pin','pin'],['hash','requiredHash']]){
      form.elements[key].readOnly=!!selected;
      form.elements[key].value=(selected||p)[value]||'';
    }
  };
  form.elements.mode.addEventListener('change',refresh);
  refresh();
}
function mods(f){
  const known=new Set(state.data.addons.map(m=>m.id));
  const stale=Object.keys(f.mods||{}).filter(id=>!known.has(id));
  return clientPack(f)+heading('托管扩展','为这座农场单独选择开服、玩家进出和过夜时执行的功能。')+
    note('扩展只在托管主机运行，原版玩家不用安装。当前支持本地声明式扩展，暂不加载 SMAPI、Harmony 或 DLL。','','box')+
    (state.data.addonWarning?note('有本地扩展未通过读取检查，请核对扩展目录。','warning'):'')+
    `<div class="row3">${state.data.addons.map((m,i)=>{
      const enabled=f.mods?.[m.id]===m.sha256;
      const disabled=f.mods?.[m.id]&&!enabled;
      return `<section class="box stack"><div class="spread">${round(['book','chest','clock'][i%3],['green','gold','blue'][i%3])}${badge('v'+m.version)}</div>
        <div><h3>${esc(m.name)}</h3><p class="sub">${esc(m.description)}</p></div>
        ${disabled?note('扩展内容已更新。核对校验值后重新启用。','warning'):''}
        <details><summary>版本校验</summary><div class="fine">${esc(m.id)}</div><div class="hash">${esc(m.sha256)}</div></details>
        <div class="checkline"><b>${enabled?'已启用':'未启用'}</b><button type="button" aria-label="${esc(m.name)}" role="switch" aria-checked="${enabled}" class="switcher" data-action="addon" data-value="${esc(m.id)}" ${owner()?'':'disabled'}></button></div></section>`;
    }).join('')}</div>`+stale.map(id=>box(esc(id),'box',note('本地文件已移走，扩展暂停执行。','warning'),owner()?plain('移除记录','drop-addon','close',id):'')).join('')+
    box('扩展动态','clock',timeline(f));
}
function settings(f){
  const header=heading('服务器设置','每座农场单独保存设置。入口在下次主机启动时恢复到当前开关状态。');
  const server=box('这座农场','gear',
    entry('home',esc(f.label),farmTypes[f.layout]||'原版农场',owner()?button('修改','settings','','small'):'','green')+
    entry('clock',mode(f),f.mode==='pause'?'玩家离开后暂停，重启主机仍从最近的过夜进度继续。':'没人在线 '+f.idle+' 秒后退出，未过夜的进度会回退。','','blue')+
    entry('cabin','小屋与角色',f.extra?'计划至少保留 '+f.extra+' 间小屋，已有小屋不拆除。':'保持已有小屋，不自动扩建。',owner()?plain('管理席位','goto','right','friends'):'')+
    `<div class="part spread"><p class="fine">${stopReason(f)||(f.running?'停服前请先在游戏中过夜。':'开启后，朋友就能通过游戏地址加入。')}</p>${statusButton(f)}</div>`);
  let account=box('面板账号','user',entry('user',esc(user().name),roles[user().role],button('修改密码','password','','small'),'green')+
    `<div class="part">${plain('退出登录','logout','logout','','red')}</div>`);
  let users='';
  if(owner()){
    users=box('管理员与权限','shield',`<div class="list">${state.data.users.map(u=>entry('user',esc(u.name),roles[u.role],u.role==='owner'?badge('所有者','online'):plain('管理','edit-user','right',u.name),'blue')).join('')}</div>
      <div class="part fine">值班管理员可查看状态、开服和停服。只读成员只能查看。下载存档、管理好友、启用扩展和更改权限由所有者操作。</div>`,button('新账号','new-user','add','small'));
  }
  return header+`<div class="columns even"><div class="stack">${server}${account}</div><div class="stack">${users}
    ${owner()?box('归档管理','chest',`<div class="stack tight"><p class="sub">归档后保留全部文件并释放端口。取回时重新分配端口，默认仅限局域网且保持停服。</p>${actions(button('归档这座农场','archive','','small', '',f.running),plain('查看归档','archives','history'))}</div>`):''}
  </div></div>`;
}
function guideSteps(){
  if(farm()?.launcher)return '<ol class="steps"><li>打开 Stardew Unified，进入「联机大厅 → 私人托管」。</li><li>填写面板地址和端口，向管理员核对证书指纹。</li><li>用自己的玩家账号登录，选择农场。如有签名包，核对发布者指纹并等待下载。</li><li>进入后选择自己的角色，过夜存档后再离开。</li></ol>';
  return `<ol class="steps"><li>启动原版游戏 1.6.15，进入合作模式。</li><li>在加入页面选择通过 IP 地址加入，粘贴地址和端口。</li><li>选择自己的角色。新朋友选择空小屋创建角色。</li><li>离开前一起上床，等到第二天再退出。</li></ol>`;
}
function showLogin(){
  state.serial++;state.data=null; resetBackups(); state.preview=null;
  $('app').hidden=true; $('welcome').hidden=false;
  if($('modal').open)$('modal').close();
  $('login').password.value='';
}
function put(node,html){
  if(node._html!==html){node.innerHTML=html;node._html=html}
}
function render(){
  if(!state.data)return;
  const f=farm(), tab=tabs.find(t=>t[0]===state.tab);
  $('welcome').hidden=true; $('app').hidden=false;
  put($('switch'),icon('home')+`<span>${esc(f?.label||'选择农场')}</span>`+icon('down'));
  put($('mobile-choice'),`<img src="/mark.svg" alt=""><span>${esc(f?.label||'农场小站')}</span>${icon('down')}`);
  put($('nav'),tabs.map(([id,image,full,mobile])=>`<button type="button" data-action="goto" data-value="${id}" class="nav-item" ${state.tab===id?'aria-current="page"':''} ${!f&&id!=='home'?'disabled':''}>
    ${icon(image)}<span class="desktop-only">${full}</span><span class="mobile-only">${mobile}</span>${id==='friends'&&f?.requests?.length?'<i class="nav-dot"></i>':''}</button>`).join(''));
  put($('page-text'),`<h1>${state.tab==='home'?'农场总览':tab[2]}</h1>`);
  const acc=`<button type="button" class="account" data-action="account">${round('user','green')}<div><b>${esc(user().name)}</b><small>${roles[user().role]}</small></div>${icon('right')}</button>`;
  put($('aside-foot'),plain('加入教程','guide','guide')+acc);
  put($('header-actions'),`<div class="desktop-only">${badge('局域网管理','online')}</div>${owner()?'<div class="desktop-only">'+button('创建服务器','create','add','primary')+'</div><div class="mobile-only">'+iconButton('创建服务器','create','add')+'</div>':''}<div class="mobile-only">${iconButton('我的账号','account','user')}</div>`);
  $('notice').hidden=!f?.live.alert;
  put($('notice'),f?.live.alert?note(esc(f.live.alert),'danger'):'');
  const view={home:overview,saves,friends,mods,settings};
  const previous=document.activeElement;
  const focused=previous?.closest('#content')?[previous.dataset.action,previous.dataset.value]:null;
  put($('content'),f?view[state.tab](f):empty());
  if(focused&&previous&&!previous.isConnected){
    const next=[...$('content').querySelectorAll('[data-action]')].find(b=>b.dataset.action===focused[0]&&b.dataset.value===focused[1]);
    next?.focus({preventScroll:true});
  }
  document.title=(f?f.label+' · ':'')+'农场小站';
}
async function api(url,params){
  const headers={'X-Farm-Panel':'1'};
  const options={headers,credentials:'same-origin',cache:'no-store'};
  if(params!==undefined){
    options.method='POST';
    if(params instanceof FormData){options.body=params}
    else {headers['Content-Type']='application/json';options.body=JSON.stringify(params)}
  }
  let response;
  try{response=await fetch(url,options)}catch{throw new Error('暂时联系不到面板，请检查家庭网络后刷新。')}
  if(response.status===401 && url!=='/api/login')showLogin();
  const result=await response.json().catch(()=>({}));
  if(!response.ok)throw new Error(result.error||'操作没有完成，请刷新后查看状态。');
  return result;
}
function resetBackups(){
  state.backups=null;state.lastDigest='';state.checkedAt=0;state.backupError=false;
}
async function refresh(){
  const serial=++state.serial;
  const data=await api('/api/status');
  if(serial!==state.serial)return;
  const firstVisit=!state.data;
  const old=state.id;
  state.data=data;
  if(!farm())state.id=data.farms[0]?.id||'';
  if(old!==state.id){state.tab='home';state.backupGroup='current';resetBackups()}
  const f=farm();
  if(f&&['home','saves'].includes(state.tab)&&(state.lastDigest!==f.save.digest||(!state.backups&&!state.backupError)||Date.now()-state.checkedAt>(state.backupError?15000:60000))){
    if(state.lastDigest!==f.save.digest||!state.backups){resetBackups();render()}
    await loadBackups();
  }
  if(serial!==state.serial)return;
  render();
  if(firstVisit)window.scrollTo({top:0});
}
async function loadBackups(){
  const serial=state.serial,f=farm();
  if(!f)return;
  try{
    const rows=await api(farmAPI('backups'));
    if(serial!==state.serial||state.id!==f.id)return;
    state.backups=rows||[];state.lastDigest=f.save.digest;state.checkedAt=Date.now();state.backupError=false;
  }catch{
    if(serial!==state.serial||state.id!==f.id)return;
    resetBackups();state.backupError=true;state.lastDigest=f.save.digest;state.checkedAt=Date.now();
    render();
  }
}
function goto(tab){
  if(!tabs.some(t=>t[0]===tab))return;
  state.serial++;
  closeDialog();state.tab=tab;
  if(tab==='saves')state.backupGroup='current';
  render();window.scrollTo({top:0});
  if(tab==='saves'||(tab==='home'&&(!state.backups||state.lastDigest!==farm()?.save.digest)))loadBackups().then(render);
}
function chooseFarm(id){
  if(!state.data.farms.some(f=>f.id===id))return;
  resetBackups();state.id=id;localStorage.setItem('farm',id);goto('home');
}
let toastTimer;
function toast(text,bad=false){
  clearTimeout(toastTimer);
  const el=$('toast');
  el.className=bad?'bad':'';el.textContent=text;el.hidden=false;
  toastTimer=setTimeout(()=>{el.hidden=true},bad?5500:3100);
}
function dialog(title,body){
  const el=$('modal');
  $('modal-body').innerHTML=`<div class="modal-head"><h2 id="modal-title">${esc(title)}</h2>${iconButton('关闭','close','close')}</div>
    <div class="modal-main stack">${body}<div id="form-error" class="error" role="alert" hidden></div></div>`;
  if(!el.open)el.showModal();
  el.scrollTop=0;
  const focus=el.querySelector('[autofocus]');
  if(focus)focus.focus({preventScroll:true});
}
function closeDialog(){if($('modal').open)$('modal').close()}
function errorText(error){
  const text=error.message||'没能完成操作，请稍后再试。';
  if($('modal').open && $('form-error')){
    $('form-error').hidden=false;$('form-error').textContent=text;
    $('form-error').scrollIntoView({block:'nearest'});
  }else if(!$('welcome').hidden){
    $('login-error').textContent=text;$('login-error').hidden=false;
  }else toast(text,true);
}
async function perform(action,element){
  if(state.busy)return;
  state.busy=true;
  if($('form-error'))$('form-error').hidden=true;
  $('login-error').hidden=true;
  const b=element?.tagName==='BUTTON'?element:null;
  if(b){b.disabled=true;b.classList.add('busy');b.setAttribute('aria-busy','true')}
  try{await action()}catch(error){errorText(error)}
  finally{
    state.busy=false;
    if(b){b.disabled=false;b.classList.remove('busy');b.removeAttribute('aria-busy')}
  }
}
async function commit(url,data,message){
  await api(url,data);resetBackups();
  try{await refresh()}finally{closeDialog()}
  toast(message);
}
async function createFarm(data){
  const f=await api('/api/farms',data);
  resetBackups();state.preview=null;state.id=f.id;state.tab='home';
  localStorage.setItem('farm',f.id);
  try{
    try{await api(farmAPI('start'),{})}
    catch(e){throw new Error('农场已创建，开服未完成。'+e.message)}
    finally{await refresh()}
  }finally{closeDialog();window.scrollTo({top:0})}
  toast('服务器已开启。复制地址就可以加入。');
}
function setupNew(){
  const maps=Object.entries(farmTypes).filter(v=>v[0]!=='Imported');
  dialog('新建农场',dialogForm('new',
    field('农场名称','name','','required maxlength="12" placeholder="例如 晴川" autofocus')+
    '<p class="fine">最多 12 个汉字、字母或数字，不能带空格。</p>'+
    select('农场地图','layout',maps,'Standard')+
    select('初始玩家席位','cabins',Array.from({length:7},(_,i)=>[i+1,(i+1)+' 人 · '+(i+1)+' 间小屋']),2)+
    note('系统自动找空闲端口。默认仅限局域网，无人时暂停。第一次加入时创建新世界。','good','leaf'),'创建并开服'));
}
function upload(){
  dialog('导入旧存档',`<div class="stack tight"><p class="sub">选择一个原版农场的 ZIP，或同时选择主文件和 SaveGameInfo。只有主文件时会在副本里补建摘要。</p>
  <label class="drop" id="drop">${icon('upload')}<b>点此选文件，或拖入存档</b><span class="fine">一次一个农场 · 最多 168 MiB</span>
  <input type="file" id="save-upload" multiple aria-label="选择游戏存档"></label>
  <details><summary>在电脑上找不到存档？</summary><p class="sub">Windows 按 Win + R，粘贴下面的路径。找到农场名称和数字组成的文件夹，把它压缩成 ZIP。</p>
    <div class="hash">%APPDATA%\\StardewValley\\Saves</div>
    <p class="sub">macOS 和 Linux 可在用户目录下的 .config/StardewValley/Saves 查看。</p></details>
  ${note('上传前请先退出原来的游戏。预检会读取副本，不会覆盖现有农场。','','shield')}</div>`);
}
async function preview(files){
  if(!files?.length)return;
  const form=new FormData();
  for(const file of files)form.append('file',file);
  dialog('核对存档','<div class="flex"><i class="loader"></i>正在检查角色、日期和文件完整性…</div>');
  let item;
  try{item=await api('/api/import',form)}
  catch(e){upload();throw e}
  state.preview=item.ticket;
  const s=item.save;
  dialog('这是要继续玩的农场吗？',dialogForm('import',
    metadata(s)+field('服务器名称','label',s.farm||'我的农场','required maxlength="36"')+
    `<label class="toggle"><input type="checkbox" name="ownerSeat" checked><span><b>允许原房主 ${esc(s.owner)} 从客户端加入</b><small class="help">保留主屋、角色编号和进度。需要兼容的 1.6.15 存档，最多另有 6 名小屋玩家。</small></span></label>`+
    (s.occupied>6?note('已有 7 名小屋玩家，主屋不能再开放。要保留这 7 个席位，请取消上面的勾选，原房主将无法从客户端选择。','warning','people'):
      note('默认不新建小屋。面板保留上传原件，再核对准备好的主存档。','good','shield'))+
    '<p class="hash">SHA-256 · '+esc(s.digest)+'</p>','确认导入并开服'));
}
function routeDialog(f){
  const used=new Set(state.data.farms.filter(x=>x.id!==f.id).map(x=>x.public));
  const ports=state.data.routes.filter(r=>!used.has(r.public)).map(r=>[r.public,'UDP '+r.public]);
  const zones=state.data.domains||[];
  const domain=f.domain||'';
  const suffix=zones.find(zone=>domain.endsWith('.'+zone))||zones[0];
  const sub=domain?domain.split('.')[0]:'farm';
  const domainFields=zones.length?`<details ${domain?'open':''}><summary>自定义子域名（可选）</summary>
    <label class="toggle"><input type="checkbox" name="useDomain" ${domain?'checked':''}><span>同时使用域名加入</span></label>
    <div class="part stack tight">${field('前缀','prefix',sub,'maxlength="63" placeholder="farm"')}${select('已有域名','zone',zones.map(z=>[z,z]),suffix)}
    <p class="fine">保存时验证 DNS 是否只指向国内入口。域名仍需配合端口，面板不会更改 DNS。</p></div>
    </details>`:note('未发现可直连的域名，仍可直接使用数字 IP。');
  dialog('国内公网入口',dialogForm('route',
    select('联机范围','enabled',[[0,'仅限局域网'],[1,'局域网和国内公网']],ports.length?1:0)+
    (ports.length?select('分配公网端口','port',ports,f.public||ports[0][0]):note('公网入口已分配给其他农场，请先释放一个端口。','warning'))+
    domainFields+note('公网只开放原版游戏。面板保留在局域网内，朋友首次加入前需批准其公网地址。','good','lock')));
}
function accountForm(u){
  const html=field('账号','name',u?.name||'','required maxlength="32" autocomplete="off" '+(u?'readonly':'autofocus'))+
    select('权限','role',[['viewer','只读成员'],['player','联机玩家'],['manager','值班管理员']],u?.role||'viewer')+
    field(u?'新密码（留空则保留原密码）':'初始密码','password','','autocomplete="new-password" minlength="12" maxlength="256" '+(u?'':'required'),'password')+
    '<p class="fine">使用至少 12 个字符。账号权限更改后，该账号的旧登录会失效。</p>';
  dialog(u?'管理账号':'新建面板账号',dialogForm(u?'edit-user':'new-user',html,u?'保存更改':'创建账号')+
    (u?plain('移除此账号','remove-user','close',u.name,'red'):''));
}
function confirmDialog(title,body,action,label,value='',danger=false){
  dialog(title,`<p class="sub">${body}</p>${actions(plain('取消','close'),button(label,action,'',danger?'danger':'primary',value))}`);
}
function settingsDialog(f){
  const body=field('服务器名称','label',f.label,'required maxlength="36"')+
    `<fieldset class="stack" ${f.running?'disabled':''}>
    ${select('最后一人离开后','mode',[['pause','暂停，保留当前进程'],['last-save','退出，回到最近的过夜存档']],f.mode)}
    ${field('空服退出等待秒数','idle',f.idle,'required min="30" max="86400"','number')}
    ${select('最少保留的小屋数','extra',[[0,'不增加小屋'],...Array.from({length:f.ownerSeat?6:7},(_,i)=>[i+1,(i+1)+' 间'])],f.extra)}
    </fieldset>`+
    (f.running?note('开服时可改名称。调整策略和小屋数量前，请先停服。'):note('不会拆除已有小屋或移动地上的物品。新增小屋需要过夜保存。'))+
    '<p class="fine">暂停只保留运行中的世界，关机或重启仍从最近的过夜存档开始。</p>';
  dialog('编辑服务器',dialogForm('settings',body));
}
async function handle(action,value){
  const f=farm();
  switch(action){
    case 'close':closeDialog();break;
    case 'goto':return goto(value);
    case 'pending':goto('friends');$('friend-list')?.scrollIntoView({block:'center'});break;
    case 'invite':invitation(f,value==='wan');break;
    case 'copy-invite':{
      const el=$('invite-message');
      try{await navigator.clipboard.writeText(el.value);closeDialog();toast('邀请已复制，可以发给朋友了。')}
      catch{el.focus();el.select();errorText(new Error('已选中邀请，请长按或按 Ctrl+C 复制。'))}
      break;
    }
    case 'status':engineStatus(f);break;
    case 'filter':state.backupGroup=value;render();break;
    case 'refresh':resetBackups();await refresh();if(!state.backupError)toast('已刷新农场状态');break;
    case 'create':dialog('创建服务器',choices());break;
    case 'new':setupNew();break;
    case 'import':upload();break;
    case 'switch':dialog('切换农场',
      `<div class="list">${state.data.farms.map(s=>`<button class="choose ${s.id===state.id?'on':''}" data-action="pick" data-value="${s.id}">${round('home','green')}<span class="wrap"><b>${esc(s.label)}</b><small>${currentDate(s.save)}</small><small>${phase(s)[0]} · ${online(s)} / ${seats(s).total} 人</small></span>${icon(s.id===state.id?'check':'right')}</button>`).join('')}</div>`+
      (owner()?actions(button('创建服务器','create','add','primary'),plain('查看归档','archives','history')):''));break;
    case 'pick':chooseFarm(value);break;
    case 'account':dialog('我的账号',entry('user',esc(user().name),roles[user().role],'','green')+
      actions(button('修改密码','password','lock'),plain('退出登录','logout','logout','','red')));break;
    case 'logout':await api('/api/logout',{});closeDialog();state.serial++;showLogin();break;
    case 'copy':
      try{await navigator.clipboard.writeText(value);toast('已复制 '+value)}
      catch{dialog('长按或选中地址复制',field('联机地址','copy',value,'readonly autofocus'))}
      break;
    case 'guide':dialog('朋友怎么加入？',guideSteps()+note('看到空小屋才能创建新角色。只选自己的存档角色，避免覆盖别人的进度。','warning','shield')+
      (f?address(shownAddress(f))+(f.public?address(shownAddress(f,true)):''):''));break;
    case 'start':return commit(farmAPI('start'),{},'入口已打开，朋友可以加入了');
    case 'stop':confirmDialog('确认停服？','已过夜的进度会保留。当天还没存档的操作会丢失，请确认大家已睡到第二天并退出。','stop-ok','确认停服','',true);break;
    case 'stop-ok':return commit(farmAPI('stop'),{},'服务器已关闭，存档已保留');
    case 'refresh-backups':await loadBackups();render();if(!state.backupError)toast('已核对备份列表');break;
    case 'restore':{
      const item=state.backups?.find(b=>b.key===value);
      if(!item&&value!=='recover'&&value!=='original')throw new Error('请刷新备份列表后重试。');
      const when=value==='recover'?'最近一份可用备份':value==='original'?'最初上传的原件':currentDate(item.save)+' · '+amount(item.save.money)+' G';
      confirmDialog('恢复到'+when+'？','核对游戏编号、原房主和存档后，在新目录启用这份进度。当前农场的备份会保留。恢复后需要重新开服。','restore-ok','确认恢复',value);break;
    }
    case 'restore-ok':return commit(farmAPI('restore'),{key:value},'存档已恢复，核对日期后即可开服');
    case 'seat':{
      const cap=seats(f);
      if(f.running){
        dialog('增加玩家席位',note('请先让大家睡到第二天并离开，再停服。','warning','clock')+
          `<p class="sub">当前 ${cap.cabins} 间小屋。停服后在联机页选择“增加一间小屋”，重新开服，朋友就可以选择空小屋建角。</p>`+
          actions(plain('知道了','close'),statusButton(f)));break;
      }
      confirmDialog('给新朋友加一席？',`将小屋总数下限设为 ${cap.planned+1} 间。引擎会在空地找可通行的位置，不移动已有物品。开服后让新朋友选空小屋，大家一起过夜保存。${cap.free?'目前还有空位，也可以直接邀请。':''}`,'seat-ok','确认新增',String(cap.planned+1));break;
    }
    case 'seat-ok':return commit(farmAPI('settings'),{label:f.label,mode:f.mode,idle:f.idle,extra:Number(value)},'新增计划已保存，开服后请过夜');
    case 'route':routeDialog(f);break;
    case 'approve':case 'friend':dialog('批准好友地址',dialogForm('friend',
      field('好友备注','name','','required maxlength="26" autofocus placeholder="例如 小林"')+
      field('好友的公网 IPv4 地址','ip',value,'required maxlength="15" inputmode="decimal" placeholder="例如 203.0.113.8"')+
      note('向朋友确认这是他正在使用的外网地址。同一出口下的其他人也可能连入。','warning','shield'),'加入好友名单'));break;
    case 'remove-friend':confirmDialog('从名单移除？','这个地址之后将无法通过公网加入，游戏里的角色和物品不受影响。','remove-friend-ok','确认移除',value,true);break;
    case 'remove-friend-ok':return commit(farmAPI('friend'),{ip:value,remove:true},'已移除好友地址');
    case 'addon':case 'drop-addon':{
      const m=state.data.addons.find(item=>item.id===value);
      const on=action==='addon' && m.sha256!==f.mods?.[value];
      return commit(farmAPI('addon'),{id:value,hash:m?.sha256||'',on},on?'扩展已启用':'扩展已停用');
    }
    case 'client-pack':await packDialog(f);break;
    case 'settings':settingsDialog(f);break;
    case 'archive':dialog('归档这座农场',dialogForm('archive',
      note('全部进度会保存在主机。归档后释放端口，可在“查看归档”中取回。')+
      field('输入服务器名称「'+esc(f.label)+'」确认','label','','required autocomplete="off"'),'归档农场'));break;
    case 'archives':dialog('已归档农场',state.data.archived?.length?state.data.archived.map(a=>
      entry('chest',esc(a.label),'取回时自动分配端口',button('取回','unarchive','history','small',a.id))).join(''):
      '<div class="empty">还没有归档的农场。</div>');break;
    case 'unarchive':await commit('/api/unarchive',{id:value},'已取回农场，默认保持停服');chooseFarm(value);break;
    case 'new-user':accountForm();break;
    case 'edit-user':accountForm(state.data.users.find(u=>u.name===value));break;
    case 'remove-user':confirmDialog('移除账号 '+value+'？','会立即注销这个账号的面板登录。农场中的游戏角色不会被删除。','remove-user-ok','移除账号',value,true);break;
    case 'remove-user-ok':return commit('/api/accounts',{action:'remove',name:value},'账号已移除');
    case 'password':dialog('修改我的密码',dialogForm('password',
      field('当前密码','old','','autocomplete="current-password" required','password')+
      field('新密码','password','','required minlength="12" maxlength="256" autocomplete="new-password"','password')+
      field('再输入一次新密码','repeat','','required minlength="12" autocomplete="new-password"','password')+
      '<p class="fine">至少 12 个字符。修改后所有设备都需要重新登录。</p>','保存新密码'));break;
  }
}
async function submitForm(form){
  const d=Object.fromEntries(new FormData(form));
  const f=farm();
  if(form.id==='login'){
    await api('/api/login',d);
    document.activeElement?.blur();
    form.password.value='';state.tab='home';
    await refresh();return;
  }
  const defaults={mode:'pause',idle:300,extra:0};
  switch(form.dataset.form){
    case 'new':return createFarm({...defaults,newName:d.name.trim(),label:d.name.trim(),layout:d.layout,cabins:Number(d.cabins)});
    case 'import':return createFarm({...defaults,ticket:state.preview,label:d.label.trim(),ownerSeat:!!d.ownerSeat});
    case 'route':{
      const on=d.enabled==='1';
      const domain=on&&d.useDomain?d.prefix.trim().toLowerCase()+'.'+d.zone:'';
      return commit(farmAPI('route'),{on,port:on?Number(d.port||0):0,domain},on?'已保存公网设置，线路注册后即可使用':'已切换到局域网');
    }
    case 'friend':return commit(farmAPI('friend'),{ip:d.ip.trim(),name:d.name.trim()},'好友地址已批准，请重新加入');
    case 'client-pack':return commit(farmAPI('client-pack'),{launcher:d.mode!=='vanilla',pack:(d.mode==='pack'||d.mode.startsWith('local-'))?{url:d.url.trim(),pin:d.pin.trim(),requiredHash:d.hash.trim(),contentId:f.pack?.contentId||''}:null},'客户端设置已保存');
    case 'settings':return commit(farmAPI('settings'),{label:d.label.trim(),idle:Number(d.idle??f.idle),extra:Number(d.extra??f.extra),mode:d.mode??f.mode},'服务器设置已保存');
    case 'archive':return commit(farmAPI('archive'),d,'农场已归档');
    case 'edit-user':case 'new-user':return commit('/api/accounts',{...d,action:form.dataset.form==='new-user'?'create':d.password?'reset':'role'},'账号设置已保存');
    case 'password':
      if(d.password!==d.repeat)throw new Error('两次输入的新密码不一致。');
      await api('/api/accounts',{name:user().name,old:d.old,password:d.password,action:'password'});
      closeDialog();showLogin();toast('密码已更新，请重新登录');break;
  }
}
document.addEventListener('submit',e=>{e.preventDefault();perform(()=>submitForm(e.target),e.submitter)});
document.addEventListener('click',e=>{
  const b=e.target.closest('[data-action]');
  if(b&&!b.disabled)perform(()=>handle(b.dataset.action,b.dataset.value||''),b);
});
document.addEventListener('change',e=>{if(e.target.id==='save-upload')perform(()=>preview(e.target.files))});
for(const event of ['dragover','dragleave','drop']){
  document.addEventListener(event,e=>{
    if(!$('drop'))return;
    e.preventDefault();$('drop').classList.toggle('dragging',event==='dragover');
    if(event==='drop')perform(()=>preview(e.dataTransfer.files));
  });
}
$('modal').addEventListener('cancel',e=>{if(state.busy)e.preventDefault()});
$('modal').addEventListener('close',()=>{
  const ticket=state.preview;
  if(ticket){state.preview=null;api('/api/discard',{ticket}).catch(()=>{})}
});
document.addEventListener('visibilitychange',()=>{if(!document.hidden&&state.data&&!state.busy&&!$('modal').open)refresh().catch(errorText)});
setInterval(()=>{
  if(!state.busy&&state.data&&!document.hidden&&!$('modal').open){
    refresh().catch(e=>{
      if(state.data){put($('notice'),note(esc(e.message)+' 当前显示上次收到的状态。','warning'));$('notice').hidden=false}
    });
  }
},5000);
api('/api/session').then(s=>{if(s.active&&!state.busy&&!state.data)return refresh()})
  .catch(e=>{if(e.message!=='请先登录')errorText(e)});
