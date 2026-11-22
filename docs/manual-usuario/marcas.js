// Desenha as marcações dos prints a partir do atributo data-marcas:
//   data-marcas="1@84,723,996,870@d | 2@839,2179,996,2222"
//   número @ x1,y1,x2,y2 (em pixels do print original) @ seta opcional (e = vinda da esquerda, d = da direita,
//   c = de cima, b = de baixo). Número "-" desenha só a caixa. O tamanho original é 1080×2400, ou o
//   informado em data-tamanho="largura,altura".
(function () {
    // Mantém cada título junto do texto e do primeiro bloco com print logo abaixo dele, para o
    // título não ficar sozinho no pé da página.
    const BLOCOS = ".passo, .duas-telas, .tres-telas, .grafico, .fluxo";
    document.querySelectorAll("h2, h3").forEach((titulo) => {
        if (titulo.closest(".passo, .perfil-cartao, .indice")) return;
        const grupo = [titulo];
        let el = titulo.nextElementSibling;
        while (el && !el.matches("h2, h3, header") && grupo.length < 4) {
            grupo.push(el);
            if (el.matches(BLOCOS)) break;
            el = el.nextElementSibling;
        }
        if (!grupo.some((g) => g.matches(BLOCOS))) return;
        const junto = document.createElement("div");
        junto.className = "mantem-junto";
        titulo.before(junto);
        grupo.forEach((g) => junto.append(g));
    });

    // Do capítulo 2 em diante, cada seção (h2) começa em página nova, exceto a primeira logo depois
    // da abertura do capítulo.
    document.querySelectorAll("h2[id]").forEach((h2) => {
        if (!/^s[2-9]-/.test(h2.id)) return;
        const bloco = h2.parentElement.matches(".mantem-junto") ? h2.parentElement : h2;
        if (bloco.previousElementSibling?.matches("header.capitulo")) return;
        bloco.classList.add("topo");
    });
})();

(function () {
    // Marcações dos prints. A tela fica limpa: só um contorno fino em volta do que importa, e o
    // número vai numa coluna ao lado do celular, ligado ao ponto por uma linha. Tudo é desenhado em
    // milímetros, porque o celular tem largura fixa no papel.
    const NS = "http://www.w3.org/2000/svg";
    const MOLDURA = 2.2;   // borda do celular (mm), a mesma do estilo.css
    const CALHA = 9;       // coluna dos números (mm)
    const RAIO = 2.6;      // raio do número (mm)
    const FOLGA = 0.6;     // distância do contorno ao conteúdo (mm)
    const LARANJA = "#EB6834";

    const svgEl = (tag, attrs) => {
        const el = document.createElementNS(NS, tag);
        Object.entries(attrs).forEach(([k, v]) => el.setAttribute(k, v));
        return el;
    };

    document.querySelectorAll("[data-marcas]").forEach((celular) => {
        const [W, H] = (celular.dataset.tamanho || "1080,2400").split(",").map(Number);
        const largura = celular.closest(".tres-telas") ? 45 : 52;   // celular (mm)
        const esquerda = !!celular.closest(".passo.invertido");      // números do lado do texto
        const escala = (largura - 2 * MOLDURA) / W;
        const altura = 2 * MOLDURA + H * escala;

        // Celular + coluna dos números, lado a lado.
        const quadro = document.createElement("div");
        quadro.className = "anotada";
        quadro.style.width = `${largura + CALHA}mm`;
        quadro.style.height = `${altura}mm`;
        celular.before(quadro);
        quadro.append(celular);
        Object.assign(celular.style, {
            width: `${largura}mm`,
            position: "absolute",
            top: "0",
            left: esquerda ? `${CALHA}mm` : "0",
        });

        const svg = svgEl("svg", {
            class: "anotacoes",
            viewBox: `0 0 ${largura + CALHA} ${altura}`,
            width: `${largura + CALHA}mm`,
            height: `${altura}mm`,
        });
        quadro.append(svg);

        const x0 = (esquerda ? CALHA : 0) + MOLDURA;
        const marcas = celular.dataset.marcas.split("|").map((t) => t.trim()).filter(Boolean).map((item) => {
            const [num, caixa] = item.split("@");
            const [x1, y1, x2, y2] = caixa.split(",").map(Number);
            return {
                num,
                x1: x0 + x1 * escala - FOLGA,
                y1: MOLDURA + y1 * escala - FOLGA,
                x2: x0 + x2 * escala + FOLGA,
                y2: MOLDURA + y2 * escala + FOLGA,
            };
        });

        // Contornos
        marcas.forEach((m) => {
            svg.append(svgEl("rect", {
                x: m.x1, y: m.y1, width: m.x2 - m.x1, height: m.y2 - m.y1, rx: 1.2,
                fill: "none", stroke: "#fff", "stroke-width": 0.9,
            }));
            svg.append(svgEl("rect", {
                x: m.x1, y: m.y1, width: m.x2 - m.x1, height: m.y2 - m.y1, rx: 1.2,
                fill: "none", stroke: LARANJA, "stroke-width": 0.45,
            }));
        });

        // Números na coluna, na altura de cada marcação, afastados se ficarem colados.
        const numerados = marcas.filter((m) => m.num !== "-")
            .map((m) => ({ ...m, alvoY: (m.y1 + m.y2) / 2 }))
            // Marcações quase na mesma altura (ex.: ícones da barra superior) ficam na ordem dos números.
            .sort((a, b) => (Math.abs(a.alvoY - b.alvoY) < 6 ? 0 : a.alvoY - b.alvoY) || (parseInt(a.num) - parseInt(b.num)));
        const espaco = 2 * RAIO + 0.8;
        let ultimo = -Infinity;
        numerados.forEach((m) => {
            m.cy = Math.max(m.alvoY, ultimo + espaco, RAIO + 0.5);
            ultimo = m.cy;
        });
        // Se passou do fim do celular, empurra o grupo de baixo para cima.
        let limite = altura - RAIO - 0.5;
        for (let i = numerados.length - 1; i >= 0; i--) {
            if (numerados[i].cy > limite) numerados[i].cy = limite;
            limite = numerados[i].cy - espaco;
        }

        const cx = esquerda ? CALHA / 2 : largura + CALHA / 2;
        numerados.forEach((m) => {
            // Linha do número até a borda do contorno mais próxima da coluna.
            const ax = esquerda ? m.x1 : m.x2;
            const ay = Math.min(Math.max(m.cy, m.y1 + 1), m.y2 - 1);
            const sx = esquerda ? cx + RAIO : cx - RAIO;
            const linha = { x1: sx, y1: m.cy, x2: ax, y2: ay };
            svg.append(svgEl("line", { ...linha, stroke: "#fff", "stroke-width": 1, "stroke-linecap": "round" }));
            svg.append(svgEl("line", { ...linha, stroke: LARANJA, "stroke-width": 0.4, "stroke-linecap": "round" }));
            svg.append(svgEl("circle", { cx: ax, cy: ay, r: 0.7, fill: LARANJA, stroke: "#fff", "stroke-width": 0.3 }));

            svg.append(svgEl("circle", { cx, cy: m.cy, r: RAIO, fill: LARANJA }));
            const t = svgEl("text", {
                x: cx, y: m.cy + 1.05, "text-anchor": "middle",
                "font-size": m.num.length > 1 ? 2.7 : 3.1, "font-weight": 700, fill: "#fff",
                "font-family": "Open Sans, Segoe UI, sans-serif",
            });
            t.textContent = m.num;
            svg.append(t);
        });
    });
})();
