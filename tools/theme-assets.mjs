export const themeInit="try{document.documentElement.dataset.theme=localStorage.getItem('lumaflow-theme')==='modern'?'modern':'classic'}catch{document.documentElement.dataset.theme='classic'}";
export const themeScript=`(()=>{
 const selector=document.getElementById('theme-toggle');
 function apply(theme){
  theme=theme==='modern'?'modern':'classic';
  document.documentElement.dataset.theme=theme;
  if(selector){selector.textContent=theme==='classic'?'Classic':'Modern';selector.setAttribute('aria-label','Switch to '+(theme==='classic'?'Modern':'Windows Classic')+' theme');selector.title='Theme: '+(theme==='classic'?'Windows Classic':'Modern');}
  const meta=document.querySelector('meta[name="theme-color"]');if(meta)meta.content=theme==='classic'?'#c0c0c0':'#101117';
  try{localStorage.setItem('lumaflow-theme',theme);}catch{}
  window.dispatchEvent(new Event('resize'));
 }
 if(selector){apply(document.documentElement.dataset.theme||'classic');selector.addEventListener('click',()=>apply(document.documentElement.dataset.theme==='classic'?'modern':'classic'));}
 window.addEventListener('storage',event=>{if(event.key==='lumaflow-theme')apply(event.newValue);});
})();`;
export const themeBaseCss=`.pixel-icon{display:none}.page-heading>div{display:flex;align-items:center;gap:12px}.theme-toggle{font-size:11px;padding:4px 9px;line-height:1.5;min-height:28px}.modern-icon{display:inline}html[data-theme=classic] .pixel-icon{display:inline-block}html[data-theme=classic] .modern-icon{display:none}html[data-theme=classic] .theme-toggle{padding:3px 8px;font-size:11px}@media(max-width:780px){.page-heading>div{gap:9px}}`;
export function scopedClassic(css){return 'html[data-theme=classic]{'+css.replace(':root{','&{')+'}';}
export function addThemePicker(html){
 const bootstrap='<script src="/theme-init.js?v=themes-2"></script>';
 html=html.replace('<head>','<head>'+bootstrap);
 html=html.replace('<button class="avatar" data-page="connect" aria-label="Connection settings">PC</button>','<button type="button" id="theme-toggle" class="secondary theme-toggle" aria-label="Switch to Modern theme">Classic</button>');
 return html.replace(/ · Classic<\/b>/,'</b>');
}
