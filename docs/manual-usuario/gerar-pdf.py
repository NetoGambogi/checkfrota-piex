"""Gera os PDFs dos manuais (um por perfil) usando o Microsoft Edge (ou Chrome) em modo headless.

Uso (na pasta docs/manual-usuario):
    pip install pypdf
    python gerar-pdf.py                    # todos os manuais
    python gerar-pdf.py motorista frota    # só os perfis informados

São duas passadas por manual: a primeira descobre em que página caiu cada título (pelos marcadores
do PDF) e a segunda grava esses números no índice.
"""

import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

from pypdf import PdfReader

PASTA = Path(__file__).resolve().parent
TEMP_HTML = PASTA / "_manual.tmp.html"

# perfil -> (HTML de origem, PDF gerado)
MANUAIS = {
    "administrador": ("manual-administrador.html", "Manual-do-Administrador-CheckFrota.pdf"),
    "frota": ("manual-frota.html", "Manual-do-Gestor-de-Frota-CheckFrota.pdf"),
    "financeiro": ("manual-financeiro.html", "Manual-do-Financeiro-CheckFrota.pdf"),
    "motorista": ("manual-motorista.html", "Manual-do-Motorista-CheckFrota.pdf"),
}

NAVEGADORES = [
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    shutil.which("msedge") or "",
    shutil.which("google-chrome") or "",
    shutil.which("chromium") or "",
]


def navegador() -> str:
    for caminho in NAVEGADORES:
        if caminho and os.path.exists(caminho):
            return caminho
    sys.exit("Microsoft Edge ou Google Chrome não encontrado.")


def imprimir(html: Path, pdf: Path) -> None:
    subprocess.run(
        [
            navegador(),
            "--headless=new",
            "--disable-gpu",
            "--no-pdf-header-footer",
            "--generate-pdf-document-outline",
            "--virtual-time-budget=10000",
            f"--print-to-pdf={pdf}",
            html.as_uri(),
        ],
        check=True,
        capture_output=True,
    )


def normalizar(texto: str) -> str:
    return re.sub(r"\s+", " ", texto).strip().lower()


def paginas_dos_titulos(pdf: Path) -> dict[str, int]:
    """Título (normalizado) -> número da página (1 = capa), lido dos marcadores do PDF."""
    leitor = PdfReader(str(pdf))
    paginas: dict[str, int] = {}

    def percorrer(itens):
        for item in itens:
            if isinstance(item, list):
                percorrer(item)
            else:
                titulo = normalizar(item.title)
                paginas.setdefault(titulo, leitor.get_destination_page_number(item) + 1)

    percorrer(leitor.outline)
    return paginas


def preencher_indice(html: str, paginas: dict[str, int]) -> str:
    """Troca o conteúdo de cada <span class="pg" data-titulo="..."> pelo número da página."""

    def trocar(m: re.Match) -> str:
        titulo = normalizar(m.group(2))
        numero = paginas.get(titulo)
        if numero is None:
            print(f"  aviso: título não encontrado nos marcadores: {m.group(2)!r}")
            numero = "?"
        return f'{m.group(1)}{numero}</span>'

    return re.sub(r'(<span class="pg" data-titulo="([^"]+)">)[^<]*</span>', trocar, html)


def gerar(origem: Path, saida: Path) -> None:
    html = origem.read_text(encoding="utf-8")

    print(f"{origem.name}: 1ª passada, descobrindo as páginas...")
    TEMP_HTML.write_text(html, encoding="utf-8")
    imprimir(TEMP_HTML, saida)
    paginas = paginas_dos_titulos(saida)

    print(f"{origem.name}: 2ª passada, gravando o índice...")
    TEMP_HTML.write_text(preencher_indice(html, paginas), encoding="utf-8")
    imprimir(TEMP_HTML, saida)

    # Confere se o índice não mudou a paginação
    if paginas_dos_titulos(saida) != paginas:
        print("  a paginação mudou com o índice; 3ª passada...")
        paginas = paginas_dos_titulos(saida)
        TEMP_HTML.write_text(preencher_indice(html, paginas), encoding="utf-8")
        imprimir(TEMP_HTML, saida)

    TEMP_HTML.unlink(missing_ok=True)
    total = len(PdfReader(str(saida)).pages)
    print(f"Pronto: {saida.name} ({total} páginas)")


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    perfis = sys.argv[1:] or list(MANUAIS)
    desconhecidos = [p for p in perfis if p not in MANUAIS]
    if desconhecidos:
        sys.exit(f"Perfil desconhecido: {', '.join(desconhecidos)}. Use: {', '.join(MANUAIS)}.")

    for perfil in perfis:
        origem, saida = MANUAIS[perfil]
        gerar(PASTA / origem, PASTA / saida)


if __name__ == "__main__":
    main()
