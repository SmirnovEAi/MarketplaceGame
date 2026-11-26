import {cpSync, mkdtempSync, rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {relative, resolve, sep, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';

const project=resolve(fileURLToPath(new URL('..',import.meta.url)));
const dist=join(project,'dist');
const published=mkdtempSync(join(tmpdir(),'marketplace-pages-'));
const ghPages=join(project,'node_modules/gh-pages/bin/gh-pages.js');

try{
  cpSync(dist,published,{recursive:true,filter:path=>{
    const entry=relative(dist,path);
    return entry!=='downloads'&&!entry.startsWith('downloads'+sep);
  }});
  execFileSync(process.execPath,[ghPages,'-d',published,'-r','https://github.com/SmirnovEAi/MarketplaceGame.git'],{
    cwd:project,
    stdio:'inherit'
  });
}finally{
  rmSync(published,{recursive:true,force:true});
}
