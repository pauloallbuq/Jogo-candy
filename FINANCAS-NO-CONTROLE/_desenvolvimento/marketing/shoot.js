const { chromium } = require('playwright'); const fs = require('fs'); const path = require('path');
const pages = require('./pages.js'); const css = fs.readFileSync(path.join(__dirname,'base.css'),'utf8');
const out = process.argv[2]; const scale = +(process.argv[3]||2);
(async()=>{ const b = await chromium.launch();
 for (const [n,p] of Object.entries(pages)) {
  const pg = await b.newPage({viewport:{width:p.w,height:p.h}, deviceScaleFactor:scale});
  fs.writeFileSync(path.join(__dirname,n+'.html'), `<!DOCTYPE html><html><head><meta charset="utf-8"><style>${css}</style></head><body>${p.html}</body></html>`);
  await pg.goto('file://'+path.join(__dirname,n+'.html')); await pg.waitForTimeout(300);
  await pg.screenshot({path: path.join(out, n+'.png')}); await pg.close(); console.log(n);
 } await b.close(); })();
