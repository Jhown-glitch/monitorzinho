// clima.js - tela de clima (ES5, px fechado p/ 1280x800). v9.50
(function () {
  var css =
  '#clima{box-sizing:border-box;height:545px;padding:18px 24px;overflow:hidden;color:#f2f5ff;font-family:Roboto,sans-serif;background:#0b0f2e;background:-webkit-linear-gradient(160deg,#1b1f5c,#070a1f);background:linear-gradient(160deg,#1b1f5c,#070a1f);-webkit-animation:clEntra .55s ease;animation:clEntra .55s ease}' +
  '#clima.noite{background:#05060f}' +
  '@-webkit-keyframes clEntra{from{opacity:0;-webkit-transform:translateX(50px)}to{opacity:1;-webkit-transform:translateX(0)}}' +
  '@keyframes clEntra{from{opacity:0;transform:translateX(50px)}to{opacity:1;transform:translateX(0)}}' +
  '@-webkit-keyframes clGira{from{-webkit-transform:rotate(0deg)}to{-webkit-transform:rotate(360deg)}}' +
  '@keyframes clGira{from{transform:rotate(0deg)}to{transform:rotate(360deg)}}' +
  '@-webkit-keyframes clFlutua{0%,100%{-webkit-transform:translateY(0)}50%{-webkit-transform:translateY(-8px)}}' +
  '@keyframes clFlutua{0%,100%{transform:translateY(0)}50%{transform:translateY(-8px)}}' +
  '@-webkit-keyframes clPulsa{0%,100%{opacity:.65;-webkit-transform:translateY(0)}50%{opacity:1;-webkit-transform:translateY(4px)}}' +
  '@keyframes clPulsa{0%,100%{opacity:.65;transform:translateY(0)}50%{opacity:1;transform:translateY(4px)}}' +
  '#clima .cl-sol{-webkit-animation:clGira 24s linear infinite;animation:clGira 24s linear infinite}' +
  '#clima .cl-nuvem{-webkit-animation:clFlutua 3.2s ease-in-out infinite;animation:clFlutua 3.2s ease-in-out infinite}' +
  '#clima .cl-chuva{-webkit-animation:clPulsa 1.1s ease-in-out infinite;animation:clPulsa 1.1s ease-in-out infinite}' +
  '#cl-topo{height:196px;overflow:hidden}' +
  '#cl-ico{float:left;width:210px;height:196px;text-align:center}' +
  '#cl-ico svg{width:180px;height:180px}' +
  '#cl-meio{float:left;width:430px}' +
  '#cl-temp{font-size:118px;font-weight:100;line-height:128px;white-space:nowrap}' +
  '#cl-mm{font-size:30px;color:#9fb0e8;white-space:nowrap}' +
  '#cl-dir{float:right;width:430px;text-align:right}' +
  '#cl-hora{font-size:76px;font-weight:300;line-height:92px;white-space:nowrap}' +
  '#cl-data{font-size:28px;color:#9fb0e8;white-space:nowrap}' +
  '#cl-aviso{color:#ffb020;font-size:24px;height:30px;white-space:nowrap}' +
  '#cl-info{height:56px;line-height:56px;font-size:30px;white-space:nowrap;overflow:hidden;border-top:1px solid rgba(255,255,255,.14);border-bottom:1px solid rgba(255,255,255,.14)}' +
  '#cl-info span{margin-right:54px}#cl-info b{color:#34e7ff;font-weight:400}' +
  '.cl-faixa{height:128px;overflow:hidden;padding-top:10px;box-sizing:border-box}' +
  '#clima .c{float:left;text-align:center;font-size:25px;white-space:nowrap;overflow:hidden}' +
  '#clima .c i{display:block;font-style:normal;height:52px}' +
  '#clima .c i svg{width:50px;height:50px}' +
  '#clima .c small{display:block;color:#34e7ff;font-size:21px}' +
  '#cl-semana{border-top:1px solid rgba(255,255,255,.14)}';
  // orcamento: 18+196+56+128+128+18 = 544px <= 545

  function el(id) { return document.getElementById(id); }
  function dois(n) { return (n < 10 ? '0' : '') + n; }
  function g(n) { return Math.round(n) + '&deg;'; }

  var SOL = '<circle cx="32" cy="32" r="13" fill="#ffc933"/><path stroke="#ffc933" stroke-width="4" stroke-linecap="round" d="M32 6v7M32 51v7M6 32h7M51 32h7M14 14l5 5M45 45l5 5M50 14l-5 5M19 45l-5 5"/>';
  var LUA = '<path fill="#cdd6ff" d="M40 10a23 23 0 1 0 14 34A19 19 0 0 1 40 10z"/>';
  var NUVEM = '<path fill="#8fa3d9" d="M19 46a11 11 0 0 1 1-22 14 14 0 0 1 26 3 10 10 0 0 1 1 19z"/>';
  var CHUVA = '<path stroke="#34e7ff" stroke-width="4" stroke-linecap="round" d="M22 51l-3 8M34 51l-3 8M46 51l-3 8"/>';
  var RAIO = '<path fill="#ffc933" d="M34 44h10l-8 8h6L27 63l5-11h-6z"/>';

  function icone(c, dia) {
    var astro = dia ? SOL : LUA, d, classe;
    if (c === 0) { d = astro; classe = dia ? 'cl-sol' : 'cl-nuvem'; }
    else if (c <= 2) { d = '<g transform="translate(16 -6) scale(.75)">' + astro + '</g>' + NUVEM; classe = 'cl-nuvem'; }
    else if (c <= 48) { d = NUVEM; classe = 'cl-nuvem'; }
    else if (c >= 95) { d = NUVEM + RAIO; classe = 'cl-chuva'; }
    else { d = NUVEM + CHUVA; classe = 'cl-chuva'; }
    return '<svg class="' + classe + '" viewBox="0 0 64 64">' + d + '</svg>';
  }

  function corUV(u) { return u < 3 ? '#5dff8f' : u < 6 ? '#ffe14d' : u < 8 ? '#ffb020' : '#ff4d8d'; }

  function coluna(largura, topo, ico, baixo, chuva) {
    return '<div class="c" style="width:' + largura + '%">' + topo + '<i>' + ico + '</i>' + baixo + '<small>' + (chuva || 0) + '%</small></div>';
  }

  function desenhar(d) {
    var raiz = el('clima'); if (!raiz || !el('cl-temp')) return;
    var a = d.current, h = d.hourly, s = d.daily, i, html = '';
    var uv = Math.round(a.uv_index);
    raiz.className = a.is_day ? '' : 'noite';
    el('cl-ico').innerHTML = icone(a.weather_code, a.is_day);
    el('cl-temp').innerHTML = g(a.temperature_2m);
    el('cl-mm').innerHTML = '&#9650; ' + g(s.temperature_2m_max[0]) + ' &nbsp; &#9660; ' + g(s.temperature_2m_min[0]);
    el('cl-info').innerHTML =
      '<span>Chuva <b>' + (s.precipitation_probability_max[0] || 0) + '%</b></span>' +
      '<span>Vento <b>' + Math.round(a.wind_speed_10m) + ' km/h</b></span>' +
      '<span>UV <b style="color:' + corUV(uv) + '">' + uv + '</b></span>';
    var nh = Math.min(6, h.time.length - 1);
    for (i = 1; i <= nh; i++) {
      html += coluna(100 / nh, h.time[i].substr(11, 2) + 'h', icone(h.weather_code[i], h.is_day[i]), g(h.temperature_2m[i]), h.precipitation_probability[i]);
    }
    el('cl-horas').innerHTML = html;
    var dias = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'S\u00e1b'];
    html = '';
    var nd = Math.min(7, s.time.length);
    for (i = 0; i < nd; i++) {
      var p = s.time[i].split('-');
      var nome = i === 0 ? 'Hoje' : dias[new Date(+p[0], p[1] - 1, +p[2]).getDay()];
      html += coluna(100 / nd, nome, icone(s.weather_code[i], 1), g(s.temperature_2m_max[i]) + ' / ' + g(s.temperature_2m_min[i]), s.precipitation_probability_max[i]);
    }
    el('cl-semana').innerHTML = html;
  }

  function buscar() {
    if (!el('clima')) return;
    var x = new XMLHttpRequest();
    x.open('GET', '/api/clima/tela?t=' + Date.now());
    x.timeout = 8000;
    x.onload = function () {
      try {
        if (x.status !== 200) throw new Error();
        desenhar(JSON.parse(x.responseText));
        if (el('cl-aviso')) el('cl-aviso').innerHTML = x.getResponseHeader('X-Desatualizado') ? 'Dados antigos' : '';
      } catch (e) { falhou(); }
    };
    x.onerror = x.ontimeout = falhou;
    x.send();
  }
  function falhou() {
    if (el('cl-aviso')) el('cl-aviso').innerHTML = 'Sem conex\u00e3o';
    setTimeout(buscar, 30000);
  }

  var ultimo = '';
  function relogio(forcar) {
    if (!el('cl-hora')) return;
    var n = new Date(), t = dois(n.getHours()) + ':' + dois(n.getMinutes());
    if (!forcar && t === ultimo) return;
    ultimo = t;
    el('cl-hora').innerHTML = t;
    el('cl-data').innerHTML = dois(n.getDate()) + '/' + dois(n.getMonth() + 1) + ' · Open-Meteo';
  }

  function montar() {
    var raiz = el('clima');
    if (!raiz) return;
    if (!document.getElementById('climaCss950')) {
      var st = document.createElement('style');
      st.id = 'climaCss950';
      st.appendChild(document.createTextNode(css));
      document.head.appendChild(st);
    }
    raiz.innerHTML =
      '<div id="cl-topo"><div id="cl-ico"></div><div id="cl-meio"><div id="cl-temp">--&deg;</div><div id="cl-mm"></div></div>' +
      '<div id="cl-dir"><div id="cl-hora"></div><div id="cl-data"></div><div id="cl-aviso"></div></div></div>' +
      '<div id="cl-info"></div><div class="cl-faixa" id="cl-horas"></div><div class="cl-faixa" id="cl-semana"></div>';
    if (window.__climaTimers) { clearInterval(window.__climaTimers[0]); clearInterval(window.__climaTimers[1]); }
    relogio(true);
    buscar();
    window.__climaTimers = [setInterval(relogio, 1000), setInterval(buscar, 300000)];
  }

  window.__climaDesenhar = montar;
  montar();
})();
