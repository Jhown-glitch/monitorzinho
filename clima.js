// clima.js - tela de clima (ES5). Desenha dentro de <div id="clima">.
(function () {
  var raiz = document.getElementById('clima');
  if (!raiz) return;

  var css =
  '#clima{box-sizing:border-box;height:100%;padding:3vh 3vw;display:-webkit-flex;display:flex;-webkit-flex-direction:column;flex-direction:column;-webkit-justify-content:space-between;justify-content:space-between;color:#f2f5ff;font-family:Roboto,sans-serif;background:#0b0f2e;background:linear-gradient(160deg,#1b1f5c,#070a1f)}' +
  '#clima.noite{background:#05060f}' +
  '#clima .l{display:-webkit-flex;display:flex;-webkit-justify-content:space-between;justify-content:space-between;-webkit-align-items:center;align-items:center}' +
  '#clima svg{width:1em;height:1em;vertical-align:middle}' +
  '#cl-temp{font-size:28vh;font-weight:100;line-height:1}' +
  '#cl-ico{font-size:24vh}' +
  '#cl-hora{font-size:11vh;font-weight:300;text-align:right}' +
  '#cl-data,#cl-mm{font-size:4vh;color:#9fb0e8}' +
  '#cl-info{font-size:4.5vh}#cl-info b{color:#34e7ff;font-weight:400}' +
  '#clima .c{text-align:center;-webkit-flex:1;flex:1;font-size:3.5vh}' +
  '#clima .c i{display:block;font-style:normal;font-size:8vh;margin:.5vh 0}' +
  '#clima .c small{display:block;color:#34e7ff;font-size:3vh}' +
  '#cl-aviso{color:#ffb020;font-size:3vh}';
  var st = document.createElement('style');
  st.appendChild(document.createTextNode(css));
  document.head.appendChild(st);

  raiz.innerHTML =
    '<div class="l"><div id="cl-ico"></div><div><div id="cl-temp">--&deg;</div><div id="cl-mm"></div></div>' +
    '<div><div id="cl-hora"></div><div id="cl-data" style="text-align:right"></div><div id="cl-aviso"></div></div></div>' +
    '<div class="l" id="cl-info"></div><div class="l" id="cl-horas"></div><div class="l" id="cl-semana"></div>';

  function el(id) { return document.getElementById(id); }
  function dois(n) { return (n < 10 ? '0' : '') + n; }
  function g(n) { return Math.round(n) + '&deg;'; }

  var SOL = '<circle cx="32" cy="32" r="13" fill="#ffc933"/><path stroke="#ffc933" stroke-width="4" stroke-linecap="round" d="M32 6v7M32 51v7M6 32h7M51 32h7M14 14l5 5M45 45l5 5M50 14l-5 5M19 45l-5 5"/>';
  var LUA = '<path fill="#cdd6ff" d="M40 10a23 23 0 1 0 14 34A19 19 0 0 1 40 10z"/>';
  var NUVEM = '<path fill="#8fa3d9" d="M19 46a11 11 0 0 1 1-22 14 14 0 0 1 26 3 10 10 0 0 1 1 19z"/>';
  var CHUVA = '<path stroke="#34e7ff" stroke-width="4" stroke-linecap="round" d="M22 51l-3 8M34 51l-3 8M46 51l-3 8"/>';
  var RAIO = '<path fill="#ffc933" d="M34 44h10l-8 8h6L27 63l5-11h-6z"/>';

  function icone(c, dia) {
    var astro = dia ? SOL : LUA, d;
    if (c === 0) d = astro;
    else if (c <= 2) d = '<g transform="translate(16 -6) scale(.75)">' + astro + '</g>' + NUVEM;
    else if (c <= 48) d = NUVEM;
    else if (c >= 95) d = NUVEM + RAIO;
    else d = NUVEM + CHUVA;
    return '<svg viewBox="0 0 64 64">' + d + '</svg>';
  }

  function corUV(u) { return u < 3 ? '#5dff8f' : u < 6 ? '#ffe14d' : u < 8 ? '#ffb020' : '#ff4d8d'; }

  function coluna(topo, ico, baixo, chuva) {
    return '<div class="c">' + topo + '<i>' + ico + '</i>' + baixo + '<small>' + (chuva || 0) + '%</small></div>';
  }

  function desenhar(d) {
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
    for (i = 1; i < h.time.length; i++) {
      html += coluna(h.time[i].substr(11, 2) + 'h', icone(h.weather_code[i], h.is_day[i]), g(h.temperature_2m[i]), h.precipitation_probability[i]);
    }
    el('cl-horas').innerHTML = html;
    var dias = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'S\u00e1b'];
    html = '';
    for (i = 0; i < s.time.length; i++) {
      var p = s.time[i].split('-');
      var nome = i === 0 ? 'Hoje' : dias[new Date(+p[0], p[1] - 1, +p[2]).getDay()];
      html += coluna(nome, icone(s.weather_code[i], 1), g(s.temperature_2m_max[i]) + ' / ' + g(s.temperature_2m_min[i]), s.precipitation_probability_max[i]);
    }
    el('cl-semana').innerHTML = html;
  }

  function buscar() {
    var x = new XMLHttpRequest();
    x.open('GET', '/api/clima/tela?t=' + Date.now());
    x.timeout = 8000;
    x.onload = function () {
      try {
        if (x.status !== 200) throw new Error();
        desenhar(JSON.parse(x.responseText));
        el('cl-aviso').innerHTML = x.getResponseHeader('X-Desatualizado') ? 'Dados antigos' : '';
      } catch (e) { falhou(); }
    };
    x.onerror = x.ontimeout = falhou;
    x.send();
  }
  function falhou() {
    el('cl-aviso').innerHTML = 'Sem conex\u00e3o';
    setTimeout(buscar, 30000);
  }

  var ultimo = '';
  function relogio() {
    var n = new Date(), t = dois(n.getHours()) + ':' + dois(n.getMinutes());
    if (t === ultimo) return;
    ultimo = t;
    el('cl-hora').innerHTML = t;
    el('cl-data').innerHTML = dois(n.getDate()) + '/' + dois(n.getMonth() + 1) + '<br><span style="font-size:2.5vh">Open-Meteo</span>';
  }

  if (window.__climaTimers) { clearInterval(window.__climaTimers[0]); clearInterval(window.__climaTimers[1]); }
  relogio();
  buscar();
  window.__climaTimers = [setInterval(relogio, 1000), setInterval(buscar, 300000)];
})();
