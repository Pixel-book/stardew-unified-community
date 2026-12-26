(() => {
"use strict";
// Original pixel icons for the shared touch launcher. Empty squares stay transparent.
const spriteRows={
 farmer:[
  ".....######.....","....#wwyyyo#....","...#wyyyyyyo#...","...#RrrrrrrR#...","..##rrRrrRrR##..",".#wwyyyyyyyyho#.","#hhoooooooooooh#",".##Oo#hwwh#oO##.","..#oh#hwwh#ho#..","..#hrhhhhhhrh#..","...#hhhRRhhh#...","....##hhhh##....","...#rb#ww#br#...","..#rrbbyybbrr#..","..#RrBBBBBBrR#..","...##########..."],
 close:[
  "................","...##......##...","..#wr#....#wr#..",".#wrrr#..#wrrr#.",".#rrrrr##rrrrR#.","..#RrrrrrrrrR#..","...#RrrrrrrR#...","....#rrrrrr#....","....#rrrrrr#....","...#wrrrrrrr#...","..#wrrrrrrrrr#..",".#wrrrR##rrrrR#.",".#rrrR#..#rrrR#.","..#rR#....#rR#..","...##......##...","................"],
 check:[
  "................",".............##.","............#wg#","...........#wgg#","..........#wggG#",".........#wggG#.",".##.....#wggG#..","#wg#...#wggG#...","#wgg#.#wggG#....","#Gggg#wggG#.....",".#GgggggG#......","..#GgggG#.......","...#GgG#........","....#G#.........",".....#..........","................"],
 next:[
  "................","....##..........","....#w#.........","....#wy#........","....#wyy#.......","....#wyyy#......","....#wyyyy#.....","....#wyyyyy#....","....#wyyyyh#....","....#wyyyh#.....","....#wyyh#......","....#wyh#.......","....#wh#........","....#h#.........","....##..........","................"],
 clock:[
  "......####......","....##yyyy##....","...#ywffffhy#...","..#ywwwwwwwhy#..",".#ywwww#wwwwhy#.",".#ywwww#wwwwhy#.","#ywwwww#wwwwwhy#","#ywwwww#wwwwwhy#","#ywwwww##wwwwhy#","#ywwwwwww#wwwhy#",".#ywwwwwww#why#.",".#yhwwwwwwwwhy#.","..#yhffffffhy#..","...#yhhhhhhO#...","....##oooo##....","......####......"],
 refresh:[
  "......#####.....","....##wgggg#.##.","...#wggggggg#g#.","..#wgG#####wgg#.",".#wgG#....#ggg#.",".#gG#....#gggg#.",".#G#.....######.",".##.............",".............##.",".######.....#g#.",".#gggg#....#gG#.",".#ggg#....#wgG#.",".#gggw#####gG#..",".#g#gggggggG#...",".##.#GGGGG##....",".....#####......"],
 folder:[
  "................","................",".######.........","#wyyyyy#........","#wyyyyyh#######.","#wyyyyyyyyyyyyh#","#hhoooooooooooh#","#wwwwwwwwwwwwwy#","#wyyyyyyyyyyyyh#","#wyyyyyyyyyyyyh#","#wyyyyyyyyyyyyh#","#wyyyyyyyyyyyyh#","#yhhhhhhhhhhhho#",".##############.","................","................"],
 import:[
  ".....######.....",".....#wggG#.....",".....#wggG#.....",".....#wggG#.....",".....#wggG#.....","..####wggG####..","..#wggggggggG#..","...#wggggggG#...","....#wggggG#....",".....#wggG#.....",".##...#gG#...##.","#wy#...##...#wy#","#wy#........#wy#","#wy##########wy#","#hhhhhhhhhhhhhO#",".##############."],
 pin:[
  ".....######.....","...##wrrrrR##...","..#wwrrrrrrrR#..","..#wrr####rrR#..",".#wrr#....#rrR#.",".#wrr#....#rrR#.",".#rrr#....#rrR#.","..#rrr####rrR#..","..#rrrrrrrrrR#..","...#rrrrrrrR#...","....#rrrrrR#....",".....#rrrR#.....","......#rR#......",".......##.......","................","................"],
 lock:[
  ".....######.....","....#wwbbbB#....","...#wb####bB#...","...#wb#..#bB#...","...#wb#..#bB#...","...#wb#..#bB#...","..############..",".#wwwwwwwwwyyh#.",".#wyyyyyyyyyyh#.",".#wyyyy##yyyyh#.",".#wyyy####yyyh#.",".#wyyyy##yyyyh#.",".#wyyyy##yyyyh#.",".#yhhhhhhhhhho#.","..############..","................"],
 sun:[".......##.......","......#yy#......","..##..#yy#..##..",".#yy#..##..#yy#.",".#yo#.####.#oy#.","..##.#wyyy#.##..","....#wwyyyy#....","###.#wyyyyy#.###","#yy.#yyyyyo#.yy#","###.#yyyyoo#.###","....#oyyooo#....","..##.#oooo#.##..",".#yy#.####.#yy#.",".#oo#.#yy#.#oo#.","..##..#yo#..##..",".......##......."],
 trophy:[
  "................","...##########...","..##wwyyyyhh##..",".#o#wwyyyyhh#o#.",".#y#wyfwwfyh#y#.",".#h#yyyyyyhh#h#.","..#o#yyyyhh#o#..","...###yyhh###...","......#yh#......","......#yh#......",".....#oyho#.....","....########....","...#rRooooRr#...","...#R#yyyy#R#...","...##########...","................"],
 farm:[
  "..............W.", ".......##...###.", "......#yy#..#h#.", ".....#yrro###h#.", "....#yrrrro#oh#.", "...#yrrfffro#o#.", "..#yrrfffffro##.", ".#yrrffhhfffoo#.", "#rrrfooooooffoo#", ".##wwwwwwwwhw##.", "..#whhhhhhhwh#..", "..#wh###w##wh#..", "..#wh#o#wbBwh#..", "..#wh#o#w##wh#..", ".g#oo#o#ooooo#g.", "GG############GG"],
 lan:[
  "................",".........####...","..####..#yyww#..",".#wyyy###yyyo#..","##yyyy#oyyyyyy#.","#ooooyyy######o#","#whhh##ohwhwho#.",".#h#h#h#h#wh#h#.",".#hwhwh#hwwwh#..","..#hwh#o####o##.","...####o#bbBbbb#","..#rrwrr#bBbbBb#",".#rrrwrrr#bbbbB#",".#RrrrrrR#BBBB#.",".#########......","................"],
 box:[
  "................","....########....","..##hhyyyyhh##..",".#wy##hhhh##yw#.",".#wo#hhhhhh#oy#.",".#yo#oooooo#oy#.",".##############.",".#yyw######wyy#.",".#ooo#yyww#ooo#.",".#poo#y##y#oop#.",".#pPo#yyyy#oPp#.",".#pPoo####ooPp#.",".#o#oooooooO#o#.",".#yy########yy#.","..##........##..","................"],
 sound:[
  "................",".......##.......","......#w#...#...",".....#wy#....#..","..###wyh#.#...#.",".#wwyyyh#..#..#.",".#wyyyyh#..#..#.",".#yyyyyh#..#..#.",".#yhhhhO#..#..#.",".#hhhhho#..#..#.",".#ooohoO#.#...#.","..###ooO#....#..",".....#oO#...#...","......#O#.......",".......##.......","................"],
 silent:[
  "................",".......##.......","......#w#.......",".....#wb#.......","..###wbB#.......",".#wwbbbB#.#...#.",".#wbbbbB#.#r.r#.",".#bbbbbB#..#r#..",".#bbbbbB#..#r#..",".#bbbbbB#.#r.r#.",".#BBBBBB#.#...#.","..###BBB#.......",".....#BB#.......","......#B#.......",".......##.......","................"],
 gear:[
  "......####......",".....#wwwb#.....","..##.#bbBb#.##..",".#wb##bbBb##wb#.","#wbbbbbbbbbBbBb#","#bBbbb####bbBBb#",".##bb#....#bb##.",".#bbB#....#Bbb#.",".#bbB#....#Bbb#.",".##bb#....#bb##.","#wbBbb####bbbBb#","#bBBBBbbbbBBBbb#",".#bB##bBBb##bb#.","..##.#bbBb#.##..",".....#bbbb#.....","......####......"],
 play:[
  "................","...##...........","...#w##.........","...#wyw##.......","...#wwyyw##.....","...#wwwwyyw##...","...#wwwwwwyyw##.","...#wwwwwwwyyyh#","...#wwwwwwyyyh#.","...#wwwwyyyh##..","...#wwyyyh##....","...#wyyh##......","...#yh##........","...###..........","................","................"],
 sprout:[
  "................","..........#####.","........##gggg#.",".......#ggggyG#.",".#####.#gggGG#..",".#gggg##gGG##...",".#ygggg#G##.....","..##GGgg#.......","....###G#.......",".......#G#......",".....##G#.......","...##hh##oo##...","..#yyhhhoohho#..",".#ooohhhhooooo#.","..############..","................"],
 down:[
  "................","................","................","................",".##############.",".#wwwwwwwwwwww#.","..#yyyyyyyyyy#..","...#yyyyyyyy#...","....#hhhhhh#....",".....#hhhh#.....","......#oo#......",".......##.......","................","................","................","................"]
};
const spriteInk={'#':'#522816',w:'#fff4c4',h:'#efad5b',o:'#aa5327',O:'#863b21',y:'#ffd04e',
 f:'#ffe3a1',r:'#e75e3d',R:'#ad302d',g:'#90d042',G:'#29834d',b:'#9fcede',B:'#567997',W:'#fffde5',p:'#a67cb8',P:'#644174'};
const pixelPaths=Object.fromEntries(Object.entries(spriteRows).map(([name,rows])=>{
 const shapes={};
 rows.forEach((row,y)=>[...row].forEach((c,x)=>{if(c!=='.')shapes[c]=(shapes[c]||'')+'M'+x+' '+y+'h1v1h-1z'}));
 return [name,Object.entries(shapes).map(([c,d])=>({d,fill:spriteInk[c]}))];
}));
const phoneUI=window.farmData.platform==='ios'||window.farmData.platform==='android';
const glyph={props:['name'],render(){
  return Vue.h('svg',{viewBox:'0 0 16 16','aria-hidden':'true',class:'glyph pixel','shape-rendering':'crispEdges'},
    pixelPaths[this.name].map(shape=>Vue.h('path',shape)));
}};
const tileArt={props:['theme','farm'],render(){
  return Vue.h('canvas',{class:this.theme?'swatch':'mini-farm','aria-hidden':'true',
    width:this.theme?308:48,height:this.theme?142:32});
},mounted(){
  if(this.theme)window.UnifiedLandscape.preview(this.$el,this.theme);
  else window.UnifiedArt.farm(this.$el,this.farm);
}};
let seq=0, waiting=new Map(), timer;
function send(value){
  if(window.chrome && window.chrome.webview) return window.chrome.webview.postMessage(value);
  if(window.UnifiedAndroid) return window.UnifiedAndroid.postMessage(value);
  if(window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.unified) return window.webkit.messageHandlers.unified.postMessage(value);
  throw new Error('请从已安装的启动器打开。');
}
// Offline nicknames refer to real SMAPI IDs. Only an explicit search sends a term to Nexus.
const nicknames={
 'Unified.SeedNotes':['春耕手册 · 播种','种子','春播'],
 'Unified.HarvestNotes':['春耕手册 · 收成','收获','收成'],
 'Annosz.UiInfoSuite2':['界面信息','信息套件','经验条','幸运','稻草人','洒水器范围','UI信息'],
 'Bouhm.NPCMapLocations':['村民位置','村民地图','NPC地图','NPC位置','人物地图','地图标记','村民定位','人物位置'],
 'spacechase0.GenericModConfigMenu':['通用模组配置菜单','模组设置','配置菜单','通用配置','GMCM'],
 'Coldopa.MiniBars':['怪物血条','血量','血槽'],
 'glymr.FurnitureOutside':['户外家具','室外家具','室外摆放'],
 'Pathoschild.ContentPatcher':['内容补丁','内容修补器','内容补丁器','CP前置','前置框架','内容包前置'],
 'Pathoschild.LookupAnything':['查询一切','万物查询','查物品','查价格','百科','万能查询'],
 'ReMapping.Vlgor':['村庄重绘','村庄改造','鹈鹕镇','地图美化','重制地图'],
 'SkullCavernElevator':['骷髅洞穴电梯','骷髅矿洞电梯','沙漠电梯','沙漠矿洞电梯']
};
const glossary=[
 ['星露谷物语扩展|星露谷扩展|星露谷扩大|星露谷大扩展|星露谷扩展包|星露谷物语拓展|星露谷拓展|大扩展|SVE','Stardew Valley Expanded'],
 ['里奇赛德村|里奇塞德|山脊村|里奇赛德|山顶村','Ridgeside Village'],
 ['东斯卡普|东崖村|东峭壁','East Scarp'],['自动化|自动收集','Automate'],
 ['通用模组配置菜单|通用菜单|模组配置|配置菜单|GMCM','Generic Mod Config Menu'],
 ['随身箱子|随身仓库|随处开箱','Chests Anywhere'],['自动钓鱼','Automatic Fishing'],
 ['跳过钓鱼|简单钓鱼','Skip Fishing Minigame'],['钓鱼助手','Fishing Assistant'],
 ['更多指环|更多戒指','More Rings'],['季节服装|季节穿搭','Seasonal Outfits'],
 ['动漫立绘|二次元立绘|日系立绘|二次元美化|动漫头像','Anime Portraits'],
 ['村民位置|NPC地图|村民地图|NPC位置|人物位置','NPC Map Locations'],['查询一切|万物查询','Lookup Anything'],
 ['内容补丁|内容修补器|CP前置','Content Patcher'],['骷髅洞电梯|沙漠电梯','Skull Cavern Elevator'],
 ['自定义NPC|新村民|新增村民','Custom NPC'],['拖拉机|拖拉机模组','Tractor Mod'],
 ['作弊菜单|金手指','CJB Cheats Menu'],['物品生成|物品生成器','CJB Item Spawner'],
 ['美化|换色','Recolor'],['肖像|立绘|头像','Portraits'],['农场地图|农场','Farm'],
 ['农舍|房屋','Farmhouse'],['家具','Furniture'],['发型','Hair'],['服装|衣服','Clothing'],
 ['汉化|中文|简体中文','Chinese'],['二次元|动漫','Anime'],['村民|人物','NPC'],
 ['钓鱼','Fishing'],['宠物','Pets'],['婚姻|结婚','Marriage'],['对话','Dialogue'],['矿洞','Mines'],
 ['背包','Backpack'],['季节','Seasonal'],['地图','Map'],['动物','Animals'],['农作物','Crops']
];
const foldTerm=s=>String(s||'').normalize('NFKC').toLowerCase().replace(/[\s_-]+/g,'');
const aliases=m=>[...(nicknames[m.id]||[]),m.name,m.id].filter(Boolean);
const numberTerm=t=>/^(?:#|nexus[:：]?)?\s*(\d+)$/i.exec(t.trim())?.[1];
function englishTerm(text,mods){
  const q=foldTerm(text);
  if(numberTerm(text))return numberTerm(text);
  const local=mods.find(m=>m.nexus&&aliases(m).some(n=>foldTerm(n)===q));
  if(local)return local.name;
  for(const [keys,term] of glossary)
    if(keys.split('|').some(k=>foldTerm(k)===q))return term;
  let result=text.trim();
  for(const [keys,term] of glossary)for(const k of keys.split('|').sort((a,b)=>b.length-a.length))
    if(/[\u3400-\u9fff]/.test(k))result=result.split(k).join(' '+term+' ');
  return result.trim().replace(/\s+/g,' ');
}
function zipText(blob){
  return new Promise((ok,fail)=>{
    const reader=new FileReader();
    reader.onerror=()=>fail(new Error('无法读取文件，请重新选择。'));
    reader.onload=()=>ok(reader.result.split(',')[1]);
    reader.readAsDataURL(blob);
  });
}

function call(action,selection,extra={}){
  const id=++seq;
  return new Promise((resolve,reject)=>{
    const request=JSON.stringify({id,action,selection,...extra});
    if(request.length>(['zip','locale'].includes(action)?204800:16384))return reject(new Error('选择的项目过多，请减少模组数量。'));
    waiting.set(id,{resolve,reject});
    try{send(request);}
    catch(e){waiting.delete(id);reject(e);}
  });
}
window.suReply=(id,result)=>{
  const p=waiting.get(id);
  if(!p)return;
  waiting.delete(id);
  if(result.ok)p.resolve(result.data);else p.reject(new Error(result.error));
};
const app=Vue.createApp({
  components:{glyph,tileArt},render:window.launchRender,
  data(){return {savingMusic:false,musicState:'paused',renderer:window.desktopRenderer||"native",phoneUI,model:window.farmData,kind:'menu',target:'',chosen:[],url:'',pin:'',requiredHash:'',
    keysOverride:null,modifier:'',pickedKey:'F1',query:'',matches:null,total:0,onlineTerm:'',fileList:null,requestId:0,searching:false,trustCode:false,showUnverified:false,riskPending:null,
    panelHost:window.farmData.panel?.address||'',panelUser:window.farmData.panel?.name||'',panelPass:'',panelCheck:null,
    hosted:null,hostedId:null,panelBusy:false,hostCreate:false,hostName:'',hostLayout:'Standard',hostCabins:2,
    page:'',tab:'local',rooms:[],looking:false,address:'',progress:'',notice:'',busy:false,launched:false,
    translation:null,translationText:'',preview:null,locales:{},selectedFarmMap:'Standard',playerName:'',savingPreference:false,
    journals:[],journalSkipped:0,journalIndex:0,loadingJournal:false,settingsReady:false,savingOption:false,gameOptions:{},
    lightDraft:null,savingLight:false,updateSending:false,clientVersion:window.suClientVersion,
    catalog:null,catalogBusy:false,catalogLimit:8,
    updateLabels:{idle:'可手动检查新版本',checking:'正在检查更新',current:'已是最新版本',skipped:'已跳过这个版本',
      downloading:'正在下载更新',available:'发现新版本',wifi:'等待 Wi-Fi 连接',paused:'已暂停，可继续下载',
      merging:'正在合并并校验文件',ready:'更新已就绪',installing:'正在再次核对更新包',requested:'已在文件夹中显示更新包',
      permission:'允许此来源安装应用后，返回这里重试。',exported:'已导出到「文件」中的 StardewUnified / Updates，请自行签名。',
      invalid:'校验失败，已停止更新。',network:'网络中断，已保留下载进度。',failed:'更新失败，请检查网络和剩余空间。',
      unavailable:'当前渠道还没有可用版本。','install-error':'安装未完成，请关闭游戏并检查剩余空间。'},
    lightModes:[['off','原版画面','farm'],['light','轻量','sprout'],['balanced','均衡','sun'],['quality','高画质','trophy'],['custom','自定义','gear']],
    lightDials:[['water','水面倒影'],['fog','晨雾与夜雾'],['rays','日光与光束'],['shadows','动态阴影'],['lights','夜间灯光'],['bloom','柔光']],
    volumes:[[1,'音乐'],[2,'音效'],[20,'环境'],[21,'脚步']],
    switches:[[0,'自动奔跑'],[11,'显示工具落点'],[12,'移动时隐藏落点'],[15,'固定工具栏'],[34,'显示高级制作信息'],[35,'显示联机过夜状态'],[3,'逐字显示对话'],[7,'显示人物头像'],[8,'显示商人头像'],[9,'菜单背景'],[10,'脚步声'],[24,'画面闪光']],
    connection:null,headings:{hosting:'私人托管',players:'本机玩家',themes:'更换主题',lighting:'画面光影',updates:'客户端更新',newfarm:'新建农场',invite:'加入房间',journals:'农民成就',farms:'我的存档',rooms:'联机大厅',mods:'模组管理',options:'游戏与启动设置',dedicated:'确认专用服'},motion:true,fontLicense:window.fontLicense};},
  computed:{
    hostedFarm(){return this.hosted?.farms.find(f=>f.id===this.hostedId)},
    prefs(){return this.model.preferences||{player:'default',players:[{id:'default',name:'Player 1'}],theme:'spring',language:'zh'}},
    musicLabel(){return this.prefs.musicMuted?'开启启动器音乐':'关闭启动器音乐'},
    musicLevel(){return this.prefs.musicMuted?0:(this.prefs.musicVolume??35)},
    player(){return this.prefs.players.find(p=>p.id===this.prefs.player)||this.prefs.players[0]},
    boundFarmers(){return Object.entries(this.model.bindings||{}).filter(([,p])=>p)},
    themes(){return [['spring','春日山谷'],['sunset','麦田黄昏'],['night','萤火星夜'],['winter','雪落松林']]},
    farmChoices(){
      const native=[['Standard','标准','大片平地，适合种植'],['Riverland','河边','群岛与水道，适合钓鱼'],
        ['Forest','森林','采集野果和硬木'],['Hills','山顶','小型采石场'],['Wilderness','荒野','夜间有怪物出没'],
        ['Four Corners','四角','分区经营，适合多人'],['Beach','海滩','沙地和漂流物'],['ModFarm_MeadowlandsFarm','草原','开局有鸡舍和蓝草']];
      const list=native.map(([type,name,detail])=>({type,name,detail,key:type,pack:null}));
      for(const m of this.model.mods.filter(m=>m.id&&m.farmMap)){
        for(const type of m.farmTypes?.length?m.farmTypes:['Custom'])list.push({key:m.id+'|'+type,type,pack:m.id,name:this.catalogName(m),
          detail:type==='Custom'?this.t('游戏内选择'):type==='Standard'?this.t('替换标准地图'):type.slice(8)});
      }
      return list;
    },
    layout(){return this.farmChoices.find(f=>f.key===this.selectedFarmMap)},
    desktop(){return ['windows','macos','linux'].includes(this.model.platform)},
    localMatches(){
      const q=foldTerm(this.query),n=numberTerm(this.query);
      const ids=new Set(this.indexResults.map(m=>m.uniqueId?.toLowerCase()).filter(Boolean));
      return this.model.mods.filter(m=>(this.kind!=='create'||!m.farmMap||m.id===this.layout?.pack) && (!q || (n?String(m.nexus)===n:ids.has(m.id?.toLowerCase())||aliases(m).some(t=>foldTerm(t).includes(q)))));
    },
    indexResults(){
      return (this.catalog?.items||[]).filter(this.inCatalog);
    },
    catalogPacks(){
      return (this.catalog?.packages||[]).filter(m=>this.inCatalog(m)&&!this.model.mods.some(x=>x.id?.toLowerCase()===m.id.toLowerCase()));
    },
    lockedMods(){
      const locked=new Set((this.model.profiles[this.key]?.required||[]).map(x=>x.toLowerCase()));
      const map=this.kind==='create'?this.layout?.pack:this.model.profiles[this.key]?.mapPack;
      if(map)locked.add(map.toLowerCase());
      const seen=new Set();
      const visit=id=>{
        const key=id.toLowerCase();
        if(seen.has(key))return;
        seen.add(key);
        const mod=this.model.mods.find(x=>x.id?.toLowerCase()===key);
        for(const dep of mod?.requires||[]){locked.add(dep.toLowerCase());visit(dep);}
      };
      for(const id of [...this.chosen,...locked])visit(id);
      return locked;
    },
    modChanges(){
      const baseline=(this.model.profiles[this.key]?.enabled||[]).map(x=>x.toLowerCase());
      const current=this.chosen.map(x=>x.toLowerCase());
      return {
        added:this.chosen.filter(x=>!baseline.includes(x.toLowerCase())),
        removed:baseline.filter(x=>!current.includes(x))
      };
    },
    canImportCode(){return this.model.platform!=='ios'},
    mapSettings(){
      if(!this.chosen.includes('Bouhm.NPCMapLocations')||this.chosen.includes('spacechase0.GenericModConfigMenu'))return null;
      return this.model.mods.find(m=>m.id==='spacechase0.GenericModConfigMenu'&&m.included);
    },
    suggestedKeys(){
      const ids=new Set(this.chosen);
      for(const id of ids){
        const m=this.model.mods.find(x=>x.id===id);
        for(const dep of m?.requires||[])ids.add(dep);
      }
      return [...new Set(this.model.mods.filter(x=>ids.has(x.id)).flatMap(x=>x.hotkeys||[]))].slice(0,8);
    },
    activeKeys(){return this.keysOverride===null?this.suggestedKeys:this.keysOverride},
    availableKeys(){return [...Array.from({length:12},(_,i)=>'F'+(i+1)),...'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789','Space','Tab','OemPipe','Home','End','PageUp','PageDown','Insert','Delete']},
    motionOff(){return !this.motion},
    journal(){return this.journals[this.journalIndex]},
    pageIcon(){return ({hosting:'lan',newfarm:'sprout',players:'farm',themes:'sun',lighting:'sun',updates:'refresh',invite:'lan',journals:'trophy',farms:'farm',rooms:'lan',mods:'box',options:'gear',dedicated:'lan'})[this.page]},
    lightLabel(){return this.lightModes.find(([id])=>id===this.model.lighting?.options.mode)?.[1]||'原版画面'},
    update(){return this.model.updates},
    updateLabel(){return this.t(this.updateLabels[this.update?.state]||'')},
    canInstall(){return ['ready','requested','permission','install-error'].includes(this.update?.state)},
    key(){return this.kind+':'+this.target},
    lastResolved(){const p=this.model.profiles[this.key];return p&&p.resolved||this.chosen},
    serverMods(){const p=this.model.profiles[this.key];return p&&p.url===this.url&&p.pin===this.pin&&p.required||[]},
    targetFarmer(){return this.kind==='lan'?this.model.bindings?.[this.target]?.name:null},
    displayTarget(){return this.kind==='create'?(this.layout?.pack?this.layout.name:this.t(this.layout?.name||'选择农场地图')):this.kind==='menu'?this.t('选择农场地图'):this.kind==='save'?this.farmName(this.target):this.hostedFarm?.label||this.preset?.name||this.target},
    preset(){return this.kind==='lan' && this.model.room?.host===this.target?this.model.room:null},
    platformLabel(){return ({windows:'Windows',ios:'iOS / iPadOS',android:'Android',macos:'macOS',linux:'Linux'})[this.model.platform]},
    recent(){return Object.keys(this.model.profiles).filter(k=>k.startsWith('lan:')).map(k=>k.substring(4)).slice(-6).reverse()},
    missing(){return this.chosen.filter(id=>!this.model.mods.some(m=>m.id && m.id.toLowerCase()===id.toLowerCase()))}
  },
  created(){
    const prev=this.model.profiles[this.model.current];
    if(prev && prev.kind!=='menu' && (prev.kind!=='save'||this.model.saves.some(s=>s.id===prev.target)))this.pick(prev.kind,prev.target);
    else if(this.model.saves.length)this.pick('save',this.model.saves[0].id);
    else this.pick('menu','');
    try{this.motion=localStorage.getItem('su-motion')!=='0'}catch{}
    window.suInstall=percent=>{
      if(this.busy&&this.launched)this.progress=percent>=0?this.t('正在安装游戏资源 ')+percent+'%':'正在载入游戏与模组…';
    };
    window.suReturn=async(message)=>{this.launched=false;this.busy=false;await this.reload();const p=this.model.profiles[this.model.current];if(p&&p.kind!=='menu')this.pick(p.kind,p.target);if(message)this.toast(message)};
    window.suImport=(ids,skipped)=>{
      const found=this.model.mods.filter(m=>m.id&&ids.some(id=>m.id.toLowerCase()===id.toLowerCase())).map(m=>m.id);
      if(this.kind!=='save' && this.kind!=='create')return;
      if(found.length>0)this.chosen=found;
      if(this.kind==='create'&&this.layout)this.chooseMap(this.layout);
      if(this.kind==='save'&&this.model.profiles[this.key]?.mapPack && !this.chosen.includes(this.model.profiles[this.key].mapPack))
        this.chosen.push(this.model.profiles[this.key].mapPack);
      this.toast(this.t('匹配 ')+found.length+this.t(' 项，待确认 ')+(ids.length-found.length+skipped)+this.t(' 项。仅采用本地唯一来源。'));
    };
    window.suNotice=this.toast;
    window.suDedicated=(info)=>{this.connection=info;this.page='dedicated';this.notice=''};
  },
  mounted(){
    document.documentElement.lang=this.prefs.language;
    window.UnifiedArt.title(this.$refs.wordmark);
    this.$sky=window.UnifiedLandscape.mount(this.$refs.landscape,this.prefs.theme);
    document.addEventListener('keydown',this.navigateMenu);
    this.$music=window.createOrchardMusic(state=>this.musicState=state);
    this.$music.update(this.musicLevel,this.launched);
    if(this.update)this.manageUpdate('auto');
  },
  beforeUnmount(){this.$music?.dispose();clearTimeout(this.$updatePoll);this.$sky?.dispose();document.removeEventListener('keydown',this.navigateMenu)},
  watch:{
    page(value,old){
      if(!old)this.$opener=document.activeElement;
      this.$nextTick(()=>{
        if(value){
          this.$refs.sheet?.scrollTo(0,0);
          this.$el.querySelector('.dialog')?.focus({preventScroll:true});
        }else if(!this.busy){
          const next=this.$opener?.isConnected?this.$opener:this.$el.querySelector('.shortcuts button');
          next?.focus({preventScroll:true});
        }
      });
    },
    launched(playing){this.$music?.update(this.musicLevel,playing)},
    musicLevel(level){this.$music?.update(level,this.launched)},
    'prefs.theme'(theme){this.$sky?.setTheme(theme)},
    'prefs.language'(lang){document.documentElement.lang=lang}
  },
  methods:{
    amount(bytes){return (bytes/1048576).toFixed(1)+' MiB'},
    async manageUpdate(query,change={}){
      if(this.updateSending||!this.update)return;
      clearTimeout(this.$updatePoll);
      this.updateSending=true;
      try{
        const next=await call('client-update',null,{query,update:query==='settings'?{...this.update.options,...change}:null});
        this.model.updates=next;
        if(next.busy)this.$updatePoll=setTimeout(()=>this.manageUpdate('status'),this.page==='updates'?650:2000);
      }catch(e){if(!['auto','status'].includes(query))this.toast(e.message)}
      finally{this.updateSending=false}
    },
    openLighting(){
      this.lightDraft={...this.model.lighting.options};
      this.open('lighting');
    },
    async saveLighting(off=false){
      if(this.savingLight)return;
      this.savingLight=true;
      try{
        const lighting=off?{...this.model.lighting.options,mode:'off'}:this.lightDraft;
        this.model.lighting=await call('lighting',null,{lighting});
        this.open('options');
        this.toast('已保存，下次启动游戏生效。');
      }catch(e){this.toast(e.message)}finally{this.savingLight=false}
    },
    navigateMenu(e){
      if(this.busy||e.isComposing||e.defaultPrevented||e.altKey||e.ctrlKey||e.metaKey)return;
      if(e.key==='Escape'){
        if(this.page&&!e.repeat){e.preventDefault();this.close()}
        return;
      }
      if(!e.key.startsWith('Arrow')||e.target.matches('select,textarea,input:not([type=checkbox])'))return;
      const scope=this.page?this.$el.querySelector('.dialog'):this.$el;
      const controls=[...scope.querySelectorAll('button:enabled,input:enabled,select:enabled,textarea:enabled')]
        .filter(el=>el.offsetWidth&&el.offsetHeight&&!el.closest('[inert]'));
      const origin=controls.includes(e.target)?e.target:null;
      let next=null;
      if(!origin){
        next=scope.querySelector(this.page?'.body [aria-pressed=true],.body button:enabled':'.start .go,.shortcuts button')||controls[0];
      }else{
        const horizontal=e.key==='ArrowLeft'||e.key==='ArrowRight';
        const sign=e.key==='ArrowLeft'||e.key==='ArrowUp'?-1:1;
        const center=el=>{const r=el.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]};
        const [x,y]=center(origin);
        let distance=Infinity;
        for(const control of controls){
          const [cx,cy]=center(control);
          const forward=sign*(horizontal?cx-x:cy-y),side=Math.abs(horizontal?cy-y:cx-x);
          if(forward<6||side>forward*2)continue;
          const score=forward+side*2;
          if(score<distance){distance=score;next=control}
        }
      }
      if(next){e.preventDefault();next.focus({preventScroll:true});next.scrollIntoView({block:'nearest',inline:'nearest'})}
    },
    t(text,compact=false){
      if(typeof text!=='string'||this.prefs.language==='zh')return text;
      const key=text.trim(),row=window.UnifiedLabels?.[key];
      if(!row)return text;
      const i=this.prefs.language==='ja'?1:0;
      return text.replace(key,()=>(compact&&row[i+2])||row[i]||key);
    },
    async music(value){
      if(this.savingMusic)return;
      this.savingMusic=true;
      // Start or silence locally on the gesture, even if the preferences write is slow.
      const level=value==='mute'?0:value==='unmute'?(this.prefs.musicVolume??35):Number(value);
      this.$music?.update(level,this.launched);
      try{
        this.model.preferences=await call('launcher-music',null,{query:value});
      }catch(e){
        // A failed disk write should not break mute for this session.
        this.model.preferences={...this.prefs,musicMuted:!level,musicVolume:level||this.prefs.musicVolume};
        this.toast('未能保存启动器音乐设置');
      }finally{this.savingMusic=false}
    },
    async preference(action,value,host){
      if(this.savingPreference)return;
      this.savingPreference=true;
      try{
        this.model=await call(action,host?{...this.selection(),kind:'lan',target:host}:null,{query:value});
        if(action==='new-player'||action==='player'){
          this.hosted=null;this.panelCheck=null;this.panelPass='';this.panelUser=this.model.panel?.name||'';this.panelHost=this.model.panel?.address||'';
        }
        if(action==='new-player'||action==='rename-player')this.playerName='';
        if(action==='theme')this.close();
      }catch(e){this.toast(e.message)}finally{this.savingPreference=false}
    },
    chooseMap(f){
      const ids=new Set(this.model.mods.filter(m=>m.id&&m.farmMap).map(m=>m.id.toLowerCase()));
      const old=this.model.profiles['create:']?.mapPack;
      if(old)ids.add(old.toLowerCase());
      this.chosen=this.chosen.filter(id=>!ids.has(id.toLowerCase()));
      this.selectedFarmMap=f.key;
      if(f.pack)this.chosen.push(f.pack);
    },
    cancelInvite(){this.pick('menu','');this.open('rooms')},
    newLayout(){
      const profile=this.model.profiles['create:'];
      this.selectedFarmMap=(profile?.mapPack?profile.mapPack+'|':'')+(profile?.farmType||'Standard');
    },
    catalogName(m){return (this.prefs.language==='zh'&&nicknames[m.id]?.[0])||m.name},
    libraryMatch(n){return this.model.mods.find(m=>m.nexus===n)},
    describeMod(m){
      if(m.problem)return this.t(m.problem);
      const info=[nicknames[m.id]?.length?m.name:'',m.version,m.nexus?'#'+m.nexus:'',this.t(m.code?'代码':'内容包')];
      if(m.requires?.length)info.push(this.t('前置 ')+m.requires.join('、'));
      if(m.id==='Bouhm.NPCMapLocations')info.unshift(this.t(this.preset?'体验服暂不同步 NPC 位置':'跨地图同步需要房主也安装'),this.t('地图按 Tab 设置需 GMCM'));
      if(m.id==='spacechase0.GenericModConfigMenu')info.unshift(this.t('在游戏内调整模组设置'));
      return info.filter(Boolean).join(' · ');
    },
    resetSearch(){this.requestId++;this.matches=null;this.fileList=null;this.onlineTerm='';this.searching=false;this.catalogLimit=8},
    inCatalog(m){
      const q=foldTerm(this.query),n=numberTerm(this.query);
      if(!q)return true;
      if(n)return String(m.nexusId)===n;
      const id=m.uniqueId||m.id;
      return [m.name,m.titleZh,id,m.category,m.summaryZh,...m.aliases,...(nicknames[id]||[])].some(s=>s&&foldTerm(s).includes(q));
    },
    async loadCatalog(refresh=false){
      if(this.catalogBusy||this.busy)return;
      this.catalogBusy=true;
      try{this.catalog=await call('catalog',null,{query:refresh?'refresh':''})}
      catch(e){if(this.tab==='find')this.toast(e.message)}
      finally{this.catalogBusy=false}
    },
    dependencyTitle(dep){
      const mod=this.model.mods.find(m=>m.id===dep.id)||this.catalog?.packages.find(m=>m.id===dep.id);
      return (mod?this.catalogName(mod):dep.id)+' ≥ '+dep.minimum;
    },
    async installCatalog(pack){
      if(this.busy||!['create','save'].includes(this.kind))return;
      this.busy=true;this.notice='';this.progress='正在校验并下载所需模组…';
      try{
        const r=await call('catalog-install',this.selection(),{modId:pack.id,version:pack.version,number:this.catalog.build});
        await this.reload();
        const local=this.model.mods.find(m=>m.id===r.selected);
        if(!local)throw new Error('请重新打开本地模组库。');
        this.checkLocal(local);
      }catch(e){this.toast(e.message)}
      finally{this.busy=false}
    },
    dismissInput(){document.activeElement?.blur?.();},
    async search(){
      this.dismissInput();
      if(!this.query.trim()||this.busy)return;
      this.resetSearch();this.notice='';this.searching=true;
      const id=this.requestId;
      this.onlineTerm=englishTerm(this.query,this.model.mods);
      try{
        const result=await call('search',null,{query:this.onlineTerm});
        if(this.requestId===id){this.matches=result.matches;this.total=result.total;}
      }catch(e){if(this.requestId===id)this.toast(e.message)}
      finally{if(this.requestId===id)this.searching=false}
    },
    async files(m){
      if(this.searching)return;
      this.fileList=null;this.searching=true;
      const id=++this.requestId;
      try{
        const list=await call('files',null,{number:m.number});
        if(this.requestId===id)this.fileList={mod:m,list};
      }catch(e){if(this.requestId===id)this.toast(e.message)}
      finally{if(this.requestId===id)this.searching=false}
    },
    checkLocal(mod){
      if(mod?.farmMap&&this.kind==='create'&&this.layout?.pack!==mod.id)return this.showMapPicker();
      if(mod?.id&&!this.chosen.includes(mod.id))this.chosen.push(mod.id);
      this.tab='local';this.query='';this.resetSearch();this.toast(this.t('已选 ')+this.catalogName(mod)+this.t('，保存后生效。'));
    },
    async validateNexus(event){
      const field=event.currentTarget.elements.namedItem('nexusKey');
      const auth=field.value.trim();
      field.value='';
      if(!auth)return this.toast('请输入你本人的 Nexus API 密钥。');
      if(this.busy)return;
      this.notice='';this.busy=true;this.progress='正在向 Nexus 验证权限…';
      try{
        const r=await call('nexus-account',null,{auth});
        this.toast(r.premium?'已验证 Premium 账号；文件仍需兼容性核验。':'已验证普通账号；可到原站按授权下载。');
      }catch(e){this.toast(e.message)}
      finally{this.busy=false}
    },
    showMapPicker(){
      this.page='newfarm';
      this.toast('已找到扩展地图，请在地图列表里选择。');
      this.$nextTick(()=>this.$refs.sheet?.querySelector('.farm-card.extension')?.scrollIntoView({block:'center'}));
    },
    async importMods(source, file){
      if(this.busy)return;
      if(source==='zip'&&(!file||!file.size||file.size>128*1024*1024||!file.name.toLowerCase().endsWith('.zip')))
        return this.toast('请选择 128 MB 以内的 ZIP 文件。');
      this.notice='';this.busy=true;this.progress='正在核对模组…';
      let ticket='';
      const trustCode=this.canImportCode&&this.trustCode;
      try{
        let r;
        if(source==='zip'){
          let offset=0;
          while(offset<file.size){
            const chunk=file.slice(offset,offset+147456);
            const data=await zipText(chunk);
            this.progress=offset+chunk.size===file.size?'正在检查压缩包…':this.t('正在导入 ')+Math.floor(100*offset/file.size)+'%';
            r=await call('zip',null,{upload:{ticket,offset,size:file.size,data,trustCode}});
            offset+=chunk.size;
            if(r.ticket){ticket=r.ticket;if(r.offset!==offset)throw new Error('导入进度不一致，请重试。')}
          }
        }else{
          this.progress='正在下载并验证服务器签名…';
          r=await call('room-pack');
        }
        await this.reload();
        this.query='';this.resetSearch();this.tab='local';
        const maps=new Set(this.model.mods.filter(m=>m.farmMap&&m.id).map(m=>m.id.toLowerCase()));
        const additions=this.kind==='create'?r.added.filter(id=>!maps.has(id.toLowerCase())):r.added;
        this.chosen=[...new Set([...this.chosen,...additions])];
        if(additions.length!==r.added.length)return this.showMapPicker();
        this.toast(this.t('已导入并选中 ')+r.added.length+this.t(' 项，校验并保存后生效。'));
      }catch(e){
        if(ticket)try{await call('cancel-zip',null,{ticket})}catch{}
        this.toast(e.message);
      }finally{this.busy=false;this.trustCode=false}
    },
    showKey(k){return k.replace('LeftControl+','Ctrl+').replace('LeftShift+','Shift+').replace('LeftAlt+','Alt+').replace(/OEMPIPE/i,'\\').replace(/(^|\+)D(\d)$/,'$1$2')},
    addKey(){
      const key=this.modifier+this.pickedKey;
      if(this.activeKeys.some(k=>this.showKey(k).toUpperCase()===this.showKey(key).toUpperCase()))return this.toast('这个按键已经添加。');
      if(this.activeKeys.length===8)return this.toast('最多设置 8 个按键，请先移除一个。');
      this.keysOverride=[...this.activeKeys,key];
    },
    removeKey(i){this.keysOverride=this.activeKeys.filter((_,idx)=>idx!==i)},
    selectTab(name){this.dismissInput();if(this.$refs.sheet)this.$refs.sheet.scrollTop=0;this.tab=name;this.resetSearch();this.trustCode=false;this.notice='';if(name==='find'&&!this.catalog)this.loadCatalog()},
    send,spark(n){return {left:(n*43%95)+'%',bottom:(n*17%37)+'%',animationDelay:(-n*1.95)+'s',animationDuration:(5+n*.85)+'s'}},
    async checkTranslation(confirm=false){
      const m=this.translation;
      if(!m||this.busy||confirm&&!this.preview)return;
      this.busy=true;
      try{
        const r=await call('locale',null,{modId:m.id,version:m.version,query:this.translationText,ticket:confirm?this.preview.digest:null});
        if(!confirm)this.preview=r;
        else{
          this.locales[m.id]=r.digest;
          this.translation=null;this.translationText='';this.preview=null;
          this.toast('已选用汉化，保存后仅对这份存档生效。');
        }
      }catch(e){this.preview=null;this.toast(e.message)}finally{this.busy=false}
    },
    async loadJournal(){
      this.loadingJournal=true;this.journals=[];this.journalIndex=0;
      try{
        const data=await call('journals');
        this.journals=data.rows;this.journalSkipped=data.skipped;
        const i=this.journals.findIndex(x=>x.mode==='save'&&this.target.endsWith('_'+x.world));
        if(this.kind==='save'&&i>=0)this.journalIndex=i;
      }catch(e){this.toast(e.message)}finally{this.loadingJournal=false}
    },
    async readOptions(){
      this.settingsReady=false;
      try{this.gameOptions=await call('game-options');this.settingsReady=true}
      catch(e){this.toast(e.message)}
    },
    async changeOption(id,value){
      if(!this.settingsReady||this.savingOption)return;
      const options={...this.gameOptions};
      if(id===null) Object.keys(options).forEach(k=>delete options[k]);
      else if(value==='') delete options[id];
      else options[id]=Number(value);
      this.savingOption=true;
      try{this.gameOptions=await call('game-options',null,{options})}
      catch(e){this.toast(e.message);await this.readOptions()}
      finally{this.savingOption=false}
    },
    saveMotion(){try{localStorage.setItem('su-motion',this.motion?'1':'0')}catch{}},
    date(t){return new Date(t).toLocaleDateString(this.prefs.language)},
    farmName(s){
      const simple=id=>id.replace(/_\d+$/,'')||id;
      const name=simple(s);
      // The game can create more than one save with exactly the same visible farmer name.
      return this.model.saves.some(f=>f.id!==s&&simple(f.id)===name)?s:name;
    },
    profileCount(key){const p=this.model.profiles[key];return p?(p.enabled.length+this.t(' 个本地模组')+(p.url?this.t(' · 已绑定整合包'):'')):this.t('首次配置')},
    toast(t){clearTimeout(timer);this.notice=this.t(t);timer=setTimeout(()=>{this.notice=''},7000)},
    apply(){
      const p=this.model.profiles[this.key], room=this.preset;
      this.chosen=this.kind==='lan'?[...(room?.enabled||[])]:p?p.enabled.slice():[];
      if(this.kind==='create')this.newLayout();
      this.locales=this.kind==='lan'?{}:{...p?.locales};
      this.keysOverride=p?.hotkeys?[...p.hotkeys]:null;
      this.pin=room?.pin||p?.pin||'';this.url=room?.url||p?.url||'';this.requiredHash=room?.requiredHash||p?.requiredHash||'';
    },
    pick(kind,target){this.hostedId=kind==='lan'?this.model.profiles['lan:'+target]?.panelFarm||null:null;this.riskPending=null;this.kind=kind;this.target=target;this.page='';this.apply();this.notice='';},
    playFarm(id){
      if(this.busy||!this.model.saves.some(f=>f.id===id))return;
      this.pick('save',id);
      return this.run(true);
    },
    configureFarm(id){
      if(this.busy||!this.model.saves.some(f=>f.id===id))return;
      this.pick('save',id);
      this.open('mods');
    },
    createFarmInGame(){
      if(this.busy)return;
      this.pick('create','');
      this.open('newfarm');
    },
    async panelAction(action,farm=''){
      if(this.panelBusy)return;
      this.panelBusy=true;this.notice='';
      const login=action==='login';
      const panel={address:this.panelHost,pin:this.panelCheck?.pin||'',name:action==='create'?this.hostName:this.panelUser,
        layout:this.hostLayout,cabins:this.hostCabins,farm};
      try {
        const job=call('panel',null,{panel,query:action,auth:login?this.panelPass:null});
        this.panelPass='';
        const r=await job;
        if(action==='probe'){this.panelCheck=r;this.panelHost=r.address}
        else if(action==='logout'){this.hosted=null;this.panelCheck=null;this.hostCreate=false}
        else {this.hosted=r;this.hostCreate=false;this.hostName=''}
      }catch(e){
        if(action==='logout'||action==='status'){this.hosted=null;this.panelCheck=null}
        if(action==='create')this.hostCreate=false;
        this.toast(e.message);
      }finally{this.panelPass='';this.panelBusy=false}
    },
    enterHosted(f){
      if(!this.hosted||!f.running||this.panelBusy)return;
      const host=this.panelHost.split(':')[0].toLowerCase()+':'+f.port;
      this.pick('lan',host);this.hostedId=f.id;
      if(f.pack){
        const trusted=this.url===f.pack.url && this.pin===f.pack.pin && this.requiredHash===f.pack.requiredHash;
        this.url=f.pack.url;this.pin=f.pack.pin;this.requiredHash=f.pack.requiredHash;
        if(!trusted){this.page='invite';this.toast('核对指纹后再保存，代码模组可以访问本机文件。');return}
      }
      return this.run(true);
    },
    enterRoom(){
      let host=this.address,invite;
      if(host.startsWith('{')){
        try{
          invite=JSON.parse(host);
          if(typeof invite.host!=='string'||typeof invite.url!=='string'||!invite.url.startsWith('https://')||
            typeof invite.pin!=='string'||!/^[a-f0-9]{64}$/i.test(invite.pin)||
            (invite.requiredHash!=null && (typeof invite.requiredHash!=='string'||!/^([a-f0-9]{64})?$/i.test(invite.requiredHash))))
            throw new Error();
          host=invite.host.trim();
        }catch{return this.toast('邀请内容不完整，请房主重新分享地址、资源链接和公钥指纹。')}
      }
      const parts=host.split(':');
      if(!parts[0]||parts[0].length>253||/[\s/]/.test(host)||parts.length>2||
        (parts.length===2&&(!/^\d{1,5}$/.test(parts[1])||+parts[1]<1||+parts[1]>65535)))
        return this.toast('请填写 IP 或域名。可在末尾加英文冒号和端口号，范围为 1 到 65535。');
      this.pick('lan',host.toLowerCase());
      if(invite){
        this.page='invite';
        this.url=invite.url;this.pin=invite.pin;this.requiredHash=invite.requiredHash||'';
        this.toast('请先与房主核对指纹，再校验并保存。');
      }
    },
    connectDedicated(){
      if(!this.connection||this.busy)return;
      this.busy=true;this.progress='正在核对专用服的签名和必需模组…';
      try{send('join')}catch(e){this.busy=false;this.toast(e.message)}
    },
    async reload(){try{this.model=await call('reload');if(this.kind==='save'&&!this.model.saves.some(f=>f.id===this.target))this.pick('menu','')}catch(e){this.toast(e.message)}},
    async discover(){if(this.looking)return;this.looking=true;try{this.rooms=(await call('discover')).rooms}catch(e){if(this.page==='rooms')this.toast(e.message)}finally{this.looking=false}},
    clearMissing(){this.chosen=this.chosen.filter(id=>!this.missing.includes(id))},
    open(p){if(this.busy||p==='mods'&&!['save','create'].includes(this.kind))return;if(p==='mods')this.beforeMods={chosen:[...this.chosen],locales:{...this.locales},keysOverride:this.keysOverride?.slice()??null,url:this.url,pin:this.pin,requiredHash:this.requiredHash,selectedFarmMap:this.selectedFarmMap};this.page=p;this.translation=null;this.preview=null;this.selectTab('local');this.query='';if(p==='journals')this.loadJournal();if(p==='options')this.readOptions();if(p==='rooms'){this.address=this.kind==='lan'?this.target:'';this.discover()} if(p==='farms'||p==='mods')this.reload()},
    close(){if(this.busy||this.panelBusy)return;
      if(this.page==='hosting'){this.panelPass='';if(this.hostCreate){this.hostCreate=false;return}this.open('rooms');return}if(this.page==='invite')return this.cancelInvite();
      if(this.page==='lighting'){if(!this.savingLight)this.open('options');return}
      if(this.page==='updates'){if(this.update?.state!=='installing')this.open('options');return}
      if(this.page==='mods'&&this.kind==='create'){Object.assign(this,this.beforeMods);this.page='newfarm';return}
      this.riskPending=null;this.page='';this.selectTab('local');this.apply()},
    selection(){return {panelFarm:this.kind==='lan'?this.hostedId:null,locales:Object.keys(this.locales).length?{...this.locales}:null,farmType:this.kind==='create'?this.layout?.type:null,mapPack:this.kind==='create'?this.layout?.pack:null,kind:this.kind,target:this.target,enabled:[...new Set(this.chosen)],hotkeys:this.keysOverride,url:this.url,pin:this.pin,requiredHash:this.requiredHash}},
    remember(){return this.run(false)},start(){return (this.kind==='menu'||this.kind==='create')?this.createFarmInGame():this.run(true)},
    confirmRisk(){
      const pending=this.riskPending;
      if(!pending || pending.key!==this.key || pending.selection!==JSON.stringify(this.selection()))return;
      return this.run(pending.launch,true);
    },
    async run(launch,confirmed=false){
      if(this.busy)return;
      if(this.kind==='lan'&&this.hostedId&&!this.hostedFarm){this.open('hosting');return this.toast('请登录面板，选择要玩的农场。')}
      if(this.kind==='create'&&!this.layout){this.page='newfarm';return this.toast('之前选择的地图已不可用，请重新选择。')}
      if(!confirmed && this.kind==='save' && (this.modChanges.added.length||this.modChanges.removed.length)){
        this.riskPending={key:this.key,selection:JSON.stringify(this.selection()),launch};
        this.page='mods';
        return;
      }
      this.riskPending=null;
      this.busy=true;this.notice='';this.progress=this.url?'正在验证签名并同步资源…':'正在核对模组和前置…';
      const selection=this.selection();
      try{
        const r=await call(launch?'prepare':'remember',selection);
        this.model.profiles[this.key]=r.profile||{...selection,resolved:r.enabled,required:r.required,resolvedKeys:r.hotkeys};
        this.page=!launch&&this.kind==='create'?'newfarm':'';
        if(launch){
          this.progress=this.kind==='lan'?'正在前往农场…':this.kind==='save'?'正在读取存档…':'正在载入游戏…';
          this.launched=true;
          // Let WebKit present the loading view before the native game takes over its main thread.
          await this.$nextTick();
          await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve())));
          send('play');
        }else{
          this.busy=false;this.toast(this.t('已保存 · 共启用 ')+r.enabled.length+this.t(' 项')+(r.added.length?this.t('，自动加入 ')+r.added.length+this.t(' 项'):''));
        }
      }catch(e){this.launched=false;this.busy=false;if(this.hostedId){this.open('hosting');if(e.message.includes('登录'))this.hosted=null}this.toast(e.message)}
    }
  }
});
app.mount('#app');
})();
