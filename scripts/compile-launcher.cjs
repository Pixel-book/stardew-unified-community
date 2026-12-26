// Build with @vue/compiler-dom at exactly the same version as the bundled runtime.
const fs=require('node:fs'),path=require('node:path'),compiler=require('@vue/compiler-dom');
if(require('@vue/compiler-dom/package.json').version!=='3.5.47')throw Error('Install @vue/compiler-dom 3.5.47');
const base=path.join(__dirname,'../src/Unified.Launcher.Shared');
// Make built-in labels reactive without rewriting user-entered names or touching the DOM after render.
let template=fs.readFileSync(path.join(base,'App.template.html'),'utf8');
const edits=[],zh=/[\u3400-\u9fff]/u,T=compiler.NodeTypes;
function edit(loc,value){edits.push([loc.start.offset,loc.end.offset,value]);}
function visit(node){
  if(node.type===T.TEXT && zh.test(node.content)){
    const text=node.content.trim();
    edit(node.loc,'{{t('+JSON.stringify(text)+')}}');
  }
  if(node.type===T.INTERPOLATION && (zh.test(node.content.content)||/^(headings\[page\]|progress|notice|text)$/.test(node.content.content.trim())))
    edit(node.content.loc,'t('+node.content.content+')');
  for(const a of node.props||[]){
    if(a.type===T.ATTRIBUTE && a.value && ['aria-label','placeholder','title'].includes(a.name)&&zh.test(a.value.content))
      edit(a.loc,':'+a.name+'="t('+JSON.stringify(a.value.content).replaceAll('"','&quot;')+')"');
    if(a.type===T.DIRECTIVE && a.name==='bind' && a.arg?.content==='aria-label'&&a.exp && zh.test(a.exp.content))
      edit(a.exp.loc,'t('+a.exp.content+')');
  }
  for(const child of node.children||[])visit(child);
}
visit(compiler.parse(template));
for(const [start,end,repl] of edits.sort((a,b)=>b[0]-a[0]))template=template.slice(0,start)+repl+template.slice(end);
const {code}=compiler.compile(template,{mode:'function',hoistStatic:true});
const output='window.launchRender=(function(){\n'+code+'\n})();\n';
let target=path.join(base,'app.render.js');
if(process.argv.includes('--check')) {
  if(fs.readFileSync(target,'utf8')!==output)throw Error('Run the compiler to refresh app.render.js');
} else fs.writeFileSync(target,output);
