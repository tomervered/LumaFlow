import {transform} from 'esbuild';
import {readdir,readFile,writeFile} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../src/wwwroot');
async function format(directory){
  for(const item of await readdir(directory,{withFileTypes:true})){
    const file=path.join(directory,item.name);
    if(item.isDirectory()){await format(file);continue;}
    const loader=item.name.endsWith('.js')?'js':item.name.endsWith('.css')?'css':null;
    if(!loader)continue;
    const result=await transform(await readFile(file,'utf8'),{loader,minify:false,target:'esnext',legalComments:'inline',...(loader==='js'?{format:'esm'}:{})});
    await writeFile(file,result.code);
  }
}
await format(root);
