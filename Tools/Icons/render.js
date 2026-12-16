const { chromium } = require('playwright');
const fs = require('fs');
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({viewport:{width:128,height:128}});
  const names = fs.readdirSync('svg').filter(f=>f.endsWith('.svg'));
  let sheet = '<body style="margin:0;background:#cdbf9f;display:flex;flex-wrap:wrap;width:770px">';
  for (const n of names) {
    const svg = fs.readFileSync('svg/'+n,'utf8');
    await p.setContent(`<html><body style="margin:0;background:transparent">${svg.replace('<svg ','<svg width="128" height="128" ')}</body></html>`);
    await p.screenshot({path:'png/'+n.replace('.svg','.png'), omitBackground:true, clip:{x:0,y:0,width:128,height:128}});
    sheet += `<div style="width:110px;text-align:center;font:11px serif">${svg.replace('<svg ','<svg width="72" height="72" ')}<br>${n.replace('.svg','')}</div>`;
  }
  await p.setViewportSize({width:770,height:420}); await p.setContent(sheet+'</body>');
  await p.screenshot({path:'sheet.png'}); await b.close();
})();
