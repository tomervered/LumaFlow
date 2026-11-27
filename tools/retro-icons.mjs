import {addThemePicker} from './theme-assets.mjs';
const icons={overview:'<path fill="#000" d="M2 2h20v15H2zM9 17h6v3h4v2H5v-2h4z"/><path fill="#fff" d="M3 3h18v12H3z"/><path fill="#008080" d="M5 5h14v8H5z"/><path fill="#0ff" d="M6 6h7v2H6z"/>',lighting:'<path fill="#000" d="M3 3h18v18H3z"/><path fill="#fff" d="M4 4h16v16H4z"/><path fill="#f00" d="M6 6h5v5H6z"/><path fill="#0a0" d="M13 6h5v5h-5z"/><path fill="#00f" d="M6 13h5v5H6z"/><path fill="#ff0" d="M13 13h5v5h-5z"/>',cooling:'<path fill="#000" d="M8 2h8v12l3 3v5H5v-5l3-3z"/><path fill="#fff" d="M10 4h4v12l3 2v2H7v-2l3-2z"/><path fill="#f00" d="M11 9h2v9h2v1H9v-1h2z"/><path fill="#008080" d="M17 5h5v2h-5zM18 10h4v2h-4z"/>'};
function icon(name){return '<svg class="pixel-icon" viewBox="0 0 24 24" aria-hidden="true" shape-rendering="crispEdges">'+icons[name]+'</svg>';}

export function decorateClassic(html){
for(const [name,symbol]of [['overview','◈'],['lighting','✧'],['cooling','❋']]){
 const re=new RegExp('(<button data-page="'+name+'"[^>]*><span>)'+symbol+'(</span>)');html=html.replace(re,(_m,a,b)=>a+'<span class="modern-icon" aria-hidden="true">'+symbol+'</span>'+icon(name)+b);
}
html=html.replace('<span class="brand-icon">⌘</span>','<span class="brand-icon"><span class="modern-icon">⌘</span>'+icon('overview')+'</span>');
html=html.replace(/<b>(1\.\d+\.\d+)<\/b>/,'<b>$1 · Classic</b>').replace('content="#101117"','content="#c0c0c0"');
return addThemePicker(html);
}
