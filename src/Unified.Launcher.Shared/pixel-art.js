// All artwork uses a fixed pixel grid. Render once without a network request or a font dependency.
(() => {
  'use strict';
  const ink='#482336',oak='#874227',cream='#fff7b8';
  function brush(canvas){
    const ctx=canvas.getContext('2d');
    ctx.clearRect(0,0,canvas.width,canvas.height);
    return (x,y,w,h,c)=>{ctx.fillStyle=c;ctx.fillRect(x,y,w,h)};
  }
  function title(canvas){
    const box=brush(canvas);
    // A seven-letter cutout sign. Join the extrusion before painting the carved top faces.
    const alphabet=[
      '0111110/1111111/1100011/1100000/1111000/0111110/0001111/0000011/1100011/1111111/0111110',
      '11111111/11111111/11011011/00011000/00011000/00011000/00011000/00011000/00011000/00111100/00111100',
      '0011100/0111110/0110110/1100011/1100011/1100011/1111111/1111111/1100011/1100011/1100011',
      '1111110/1111111/1100011/1100011/1100011/1111110/1111100/1101110/1100110/1100011/1100011',
      '1111100/1111110/1100111/1100011/1100011/1100011/1100011/1100011/1100111/1111110/1111100',
      '1111111/1111111/1100011/1100000/1111100/1111100/1100000/1100000/1100011/1111111/1111111',
      '110000011/110000011/110000011/110000011/110010011/110111011/110111011/111111111/011101110/011101110/001000100'
    ];
    const mask=new Uint8Array(208*72);
    let left=14;
    alphabet.forEach((glyph,i)=>{
      const rows=glyph.split('/'),top=14+[3,1,0,-1,0,1,3][i];
      rows.forEach((row,j)=>{
        for(let x=0;x<row.length;x++)if(row[x]==='1'){
          const y0=top+Math.round(j*2.3),y1=top+Math.round((j+1)*2.3);
          for(let y=y0;y<y1;y++)mask.fill(1,208*y+left+3*x,208*y+left+3*x+3);
        }
      });
      left+=rows[0].length*3+4;
    });
    const pixels=cb=>mask.forEach((filled,n)=>{if(filled)cb(n%208,Math.floor(n/208),n)});
    pixels((x,y)=>{box(x-2,y-1,5,8,ink);box(x-1,y-2,3,10,ink)});
    pixels((x,y)=>box(x-1,y,3,6,oak));
    pixels((x,y)=>box(x-1,y-1,3,5,'#b15a29'));
    pixels((x,y,n)=>{
      const grain=(x+7*y)%23;
      let c=y<23?'#ffdb62':y<31?'#ffc047':'#ed8d30';
      if(grain<6&&y%4===0)c=y<26?'#ffed89':'#ffb03b';
      if(!mask[n+1]||!mask[n+208])c='#c36526';
      else if(!mask[n-208]||!mask[n-1])c=cream;
      else if(!mask[n-416])c='#fff292';
      else if(!mask[n+416])c='#e68129';
      box(x,y,1,1,c);
    });
    const star=(x,y,c)=>{box(x-2,y,5,1,c);box(x,y-2,1,5,c);box(x-1,y-1,3,3,c);box(x,y,1,1,'#fff')};
    for(const [x,y] of [[17,21],[53,16],[73,17],[97,17],[139,33],[149,18],[189,22]]){
      box(x,y,2,2,'#9e5024');box(x,y,1,1,cream);
    }
    // Hanging lower board and its two chain links.
    for(const x of [72,133]){
      box(x-1,39,5,13,ink);box(x,40,3,11,'#b66c39');box(x,41,1,9,cream);box(x-1,44,5,2,ink);
    }
    function plank(x,y,w,h,c){
      box(x+2,y,w-4,h,c);box(x+1,y+1,w-2,h-2,c);box(x,y+2,w,h-4,c);
    }
    plank(56,47,96,23,ink);plank(57,48,94,20,oak);plank(58,48,92,18,'#f39939');
    plank(59,49,90,15,'#ffde79');plank(60,50,88,14,'#c17031');plank(61,51,86,13,'#803b26');
    for(let y=52;y<64;y+=3)for(let x=63+y%5;x<140;x+=13)box(x,y,6,1,'#944d29');
    for(const x of [64,141]){
      box(x-1,56,4,4,ink);box(x-1,56,3,3,'#d98d45');box(x-1,56,2,1,cream);
    }
    const small=['10001/10001/10001/10001/10001/10001/01110','10001/11001/11001/10101/10011/10011/10001',
      '111/010/010/010/010/010/111','11111/10000/10000/11110/10000/10000/10000','111/010/010/010/010/010/111',
      '11111/10000/10000/11110/10000/10000/11111','11110/10001/10001/10001/10001/10001/11110'];
    for(const dy of [1,0]){
      let x=73;
      for(const rows of small.map(s=>s.split('/'))){
        rows.forEach((r,y)=>[...r].forEach((v,i)=>{if(v==='1')box(x+i,54+y+dy,1,1,dy?ink:cream)}));
        x+=rows[0].length+5;
      }
    }
    // Leaf clusters, a tiny bluebird, and blossoms.
    const tones={k:'#343137',d:'#205139',g:'#49993e',l:'#aada40',y:'#ffdc4e',p:'#f2616b',w:'#fff5be',b:'#3f81b0',a:'#72cbe7',o:'#f09232'};
    function sprite(x,y,s,dir=1){
      s.split('/').forEach((row,j)=>[...row].forEach((a,i)=>{if(tones[a])box(x+i*dir,y+j,1,1,tones[a])}));
    }
    const leaf='..dddddd/.dllllgd/dllgggd./dlgggd../dggdd.../ddd.....',bloom='..pp../.pwwp./ppwwpp/pwyywp/.pyyp./.pppp.';
    for(const dir of [1,-1]){
      const x=dir===1?3:204;
      sprite(x+14*dir,36,leaf,-dir);sprite(x+10*dir,31,leaf,-dir);sprite(x+8*dir,26,leaf,-dir);
      sprite(x+19*dir,42,leaf,dir);sprite(x+28*dir,43,leaf,dir);sprite(x+16*dir,41,bloom,dir);
      sprite(x+49*dir,56,leaf,-dir);sprite(x+43*dir,52,leaf,-dir);sprite(x+44*dir,58,bloom,dir);
      sprite(x+48*dir,53,leaf,dir);
    }
    sprite(30,3,leaf);sprite(32,7,leaf,-1);sprite(34,9,bloom);
    sprite(151,0,'...kkkk........../..kaaaak........./.kaaaabbk......../.kakwabbk.....kk./kkawwabbkkkkkkaak/yokwwwaaaaabbbbk./..kwwwabbbbbbbk../...kwwwbbbbkkk.../...kwwwwwbbk...../....kkwwwkk....../......kkk......../.....o..o......../....oo.oo........');
    star(61,6,cream);star(188,9,cream);star(120,46,cream);
  }

  // Illustrate the terrain type without reading a save, map, or artwork from a mod.
  function farm(canvas,type){
    const box=brush(canvas),grass='#92be48',water='#50c9db',sand='#ffda86',soil='#dc9951';
    const beach=type==='Beach',wild=type==='Wilderness',meadow=type==='ModFarm_MeadowlandsFarm';
    const ground=beach?sand:meadow?'#77b996':wild?'#5a7687':grass;
    const pond=(x,y,w,h)=>{
      for(let j=-h;j<=h;j++){
        const span=Math.round(w*Math.sqrt(1-j*j/(h*h)));
        box(x-span-1,y+j,2*span+3,1,'#307698');box(x-span,y+j,span*2+1,1,water);
      }
      box(x-2,y-1,4,1,'#c9ffff');box(x+1,y+1,3,1,'#c9ffff');
    };
    function tree(x,y){
      box(x,y,2,3,oak);box(x-2,y-5,6,6,'#276045');box(x-1,y-7,4,7,'#32844d');
      box(x-2,y-4,4,3,'#52a240');box(x,y-7,2,4,'#89bc34');box(x-1,y-5,2,1,'#b1d044');
    }
    box(0,0,48,32,ground);
    for(let i=0;i<55;i++)box(i*11%48,i*7%31,2,1,beach?soil:meadow?'#489892':wild?'#344969':'#b8d553');
    box(33,10,3,22,beach?soil:sand);box(0,12,35,2,sand);
    if(type==='Standard'||meadow){
      box(5,8,22,17,soil);
      for(let j=10;j<24;j+=4)for(let i=7;i<26;i+=4){
        box(i,j+1,3,2,oak);box(i+1,j,2,2,meadow?'#68c6df':'#428246');
      }
    }
    if(type==='Riverland'){
      for(let y=0;y<32;y++){const x=Math.round(17+6*Math.sin(y/6));box(x,y,10,1,'#307698');box(x+1,y,8,1,water)}
      pond(7,8,14,4);pond(39,23,21,4);box(15,14,16,3,oak);box(16,14,14,2,sand);
    }else if(type==='Four Corners'){
      box(0,14,48,4,'#457638');box(22,0,4,32,'#457638');
      box(20,12,8,8,sand);pond(8,26,6,3);box(4,4,13,8,soil);
    }else if(type==='Hills'){
      for(let i=0;i<4;i++){
        box(i*6,i*4,17,14,'#9d5734');box(i*6,i*4,17,10,'#f0ae61');
        box(3+i*6,4+i*4,3,2,'#766669');
      }
      pond(5,28,11,5);
    }else if(beach){
      pond(44,33,45,12);pond(1,13,8,16);box(29,19,4,9,oak);box(29,18,3,8,soil);
    }else if(type==='Custom'){
      box(3,4,42,24,'#855332');box(4,5,40,22,sand);
      for(let i=0;i<11;i++)box(7+i*3,15+Math.round(4*Math.sin(i)),2,1,oak);
      box(32,8,3,10,'#af3150');box(28,12,11,2,'#af3150');
      return;
    }else pond(wild?20:40,wild?18:25,wild?12:6,wild?7:4);
    for(let i=0;i<(type==='Forest'?23:4);i++)tree(2+i*13%28,4+i*11%(type==='Forest'?25:4));
    tree(4,27);tree(10,30);
    box(29,5,11,7,oak);box(30,7,9,5,'#ffdc95');box(33,9,3,3,oak);
    for(let y=0;y<6;y++){box(32-y,2+y,5+2*y,1,ink);box(33-y,2+y,3+2*y,1,y%2?'#ed6242':'#bd3933')}
    if(meadow){box(26,19,4,3,'#fefbec');box(28,18,2,2,'#fff');box(30,19,1,1,'#e27a20')}
  }
  window.UnifiedArt={title,farm};
})();
