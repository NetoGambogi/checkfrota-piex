"""Gera o PDF do manual a partir do manual.html usando o Microsoft Edge (ou Chrome) em modo headless.

Uso (na pasta docs/manual-usuario):
    pip install pypdf
    python gerar-pdf.py

São duas passadas: a primeira descobre em que página caiu cada título (pelos marcadores do PDF)
e a segunda grava esses números no índice. O resultado é o Manual-do-Usuario-CheckFrota.pdf.
"""

import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

from pypdf import PdfReader

PASTA = Path(__file__).resolve().parent
ORIGEM = PASTA / "manual.html"
TEMP_HTML = PASTA / "_manual.tmp.html"
SAIDA = PASTA / "Manual-do-Usuario-CheckFrota.pdf"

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


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    html = ORIGEM.read_text(encoding="utf-8")

    print("1ª passada: descobrindo as páginas...")
    TEMP_HTML.write_text(html, encoding="utf-8")
    imprimir(TEMP_HTML, SAIDA)
    paginas = paginas_dos_titulos(SAIDA)

    print("2ª passada: gravando o índice...")
    TEMP_HTML.write_text(preencher_indice(html, paginas), encoding="utf-8")
    imprimir(TEMP_HTML, SAIDA)

    # Confere se o índice não mudou a paginação
    if paginas_dos_titulos(SAIDA) != paginas:
        print("  a paginação mudou com o índice; 3ª passada...")
        paginas = paginas_dos_titulos(SAIDA)
        TEMP_HTML.write_text(preencher_indice(html, paginas), encoding="utf-8")
        imprimir(TEMP_HTML, SAIDA)

    TEMP_HTML.unlink(missing_ok=True)
    total = len(PdfReader(str(SAIDA)).pages)
    print(f"Pronto: {SAIDA.name} ({total} páginas)")


if __name__ == "__main__":
    main()
