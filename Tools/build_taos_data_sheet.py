"""Planilha dos monstros de Tao's Adventure: elemento, magias, comandos, traits e atributos do nivel 1 ao 99.

1. No Editor parado: Validation/Guests/Dump.cs (grava Validation/Guests/dump.json com o que o jogo calcula).
2. python Tools/build_taos_data_sheet.py  ->  Documentation/TaosMonsters.xlsx   (precisa de openpyxl)
Os textos dos comandos e traits ficam aqui: se um numero mudar no codigo, mudar tambem COMMANDS/TRAITS/PASSIVES.
"""
import json
from pathlib import Path

from openpyxl import Workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
from openpyxl.utils import get_column_letter

PROJECT = Path(__file__).resolve().parents[1]
ELEMENT = {1: "Fogo", 2: "Água", 4: "Vento"}
TINT = {1: "FBE3DC", 2: "DDEBF8", 4: "E2F1DC"}
# comando: (PM, alcance, efeito)
COMMANDS = {
    "DeForth": (16, "em si ou num aliado", "Magia de cura forte. Entra ao subir para o nível 40 ou mais, se houver espaço entre as três magias."),
    "Investida flamejante": (10, "até 4 casas em linha", "Corre em chamas até o alvo e golpeia com +25% de ataque, dano de fogo."),
    "Mau-olhado": (12, "até 3 casas em linha", "Rouba vida: poder 8, sem elemento; recupera os PV que tirou."),
    "Enrolar": (8, "em si mesmo", "Por 3 turnos recebe só 1/4 do dano e continua agindo normalmente."),
    "Entrar no casco": (14, "em si mesmo", "Por 3 turnos nada o fere, e ele não faz mais nada."),
    "Vácuo da morte": (14, "até 4 casas em linha", "Puxa o primeiro inimigo da linha para perto e fere: poder 12, sem elemento."),
    "Capturar": (12, "casa vizinha", "Por até 4 turnos o alvo não anda, não teleporta e não sai do andar, mas ainda ataca e usa magia. Acaba se o Gonphanto se afastar."),
    "Dança Boing-Boing": (14, "ele e Koh a até 2 casas", "+20 pontos de esquiva contra golpes físicos por 10 turnos."),
    "Sugar sangue": (10, "casa vizinha", "Golpe físico que recupera em PV o dano causado. Refletido por espelho mágico, não tem efeito."),
    "Gosma / Sugar sangue": (10, "gosma: até 4 casas em linha; mordida: casa vizinha", "Longe: gosma que deixa lento por 6 turnos (o alvo pode resistir). Perto: golpe que recupera em PV o dano causado; refletido, não tem efeito."),
    "Autodestruição": (1, "as 8 casas em volta", "Explosão de fogo, poder 30, em todos os inimigos vizinhos; ele cai com 0 PV. Selvagem: só abaixo de 40% dos PV."),
    "Tempestade dourada": (18, "aliados a até 4 casas", "Cura 1/4 dos PV máximos de cada aliado, ele incluído. Não causa dano."),
    "Mega Flash": (14, "inimigos à vista a até 4 casas", "Cega por 5 turnos; cada alvo pode resistir."),
    "Tumna": (15, "até 3 casas em linha", "40% de chance de transformar o alvo em sapo por 6 turnos. Imunes e chefes resistem."),
    "Olhar maluco": (10, "até 3 casas em linha", "Deixa o alvo confuso por 4 turnos; ele pode resistir."),
    "Cobrir": (8, "Koh", "Aprendido no nível 40: por 4 turnos, ao lado de Koh, recebe no lugar dele os golpes, com metade do dano."),
}
TRAITS = {
    "Amigo Leal": "A armadilha de teleporte e o sequestro do Garuda não o levam embora.",
    "Bom Garoto": "+5% de sorte.",
    "Imune a virar sapo": "Não pode virar sapo.",
    "Euforia": "Atributos e nível não podem ser reduzidos.",
    "Passo ligeiro": "+5% de esquiva.",
    "Coração Puro": "Toda cura de PV e PM recebida vale o dobro (não conta a recuperação lenta por turno).",
}
PASSIVES = {
    73: "Selvagem, ignora todos até ser ferido.",
    75: "Ferrão: cada golpe tem 25% de chance de paralisar por 3 turnos.",
    76: "Anda até duas casas por turno.",
}
NOTES = {81: "Só chefe do 95º andar da segunda torre, sem ovo. Na luta usa valores próprios: 500 PV, 700 PM, ATQ 170, DEF 150. "
             "Recebe metade do dano enquanto tiver pelo menos metade do PM. Golpes: Vácuo, Azaração, Empalar, Bola da Morte e "
             "Investida flamejante; Regeneração demoníaca: 100 PM por 200 PV."}
FONT = "Arial"
HEAD = PatternFill("solid", fgColor="2B3A55")
LINE = Border(bottom=Side(style="thin", color="D5D9E0"))


def table(ws, header, rows, widths, row, fills=None):
    for c, text in enumerate(header, 1):
        cell = ws.cell(row, c, text)
        cell.font, cell.fill = Font(name=FONT, bold=True, color="FFFFFF", size=10), HEAD
        cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
        ws.column_dimensions[get_column_letter(c)].width = widths[c - 1]
    ws.row_dimensions[row].height = 30
    for r, values in enumerate(rows, row + 1):
        longest = 1
        for c, value in enumerate(values, 1):
            cell = ws.cell(r, c, value)
            text = isinstance(value, str)
            cell.font, cell.border = Font(name=FONT, size=10, bold=c == 1 and text), LINE
            cell.alignment = Alignment(horizontal="left" if text else "center", vertical="center", wrap_text=text)
            if isinstance(value, int):
                cell.number_format = "#,##0"
            if text:
                longest = max(longest, -(-len(value) // max(int(widths[c - 1] * .95), 1)))
        if longest > 1:
            ws.row_dimensions[r].height = 13.5 * longest + 3
        if fills:
            for c in fills[r - row - 1][0]:
                ws.cell(r, c).fill = PatternFill("solid", fgColor=fills[r - row - 1][1])


def title(ws, text, note):
    ws["A1"], ws["A2"] = text, note
    ws["A1"].font, ws["A2"].font = Font(name=FONT, bold=True, size=14), Font(name=FONT, size=9, italic=True, color="5A6270")
    ws.sheet_view.showGridLines = False


def spell(s):
    return "—" if not s else f"{s['name']} ({s['mp']} PM)"


def main():
    data = json.loads((PROJECT / "Validation/Guests/dump.json").read_text(encoding="utf-8"))
    units, floors = data["units"], data["floors"]
    names = {u["id"]: u["name"] for u in units}
    before = {int(u["evolvesInto"], 16): u for u in units if u["evolvesInto"]}

    def where(u):
        f = floors.get(str(u["id"]))
        if not f:
            return "2ª torre, 95º andar (chefe)"
        if f[0] == 0:
            return "Só na 2ª torre"
        if f[0] < 0:
            return "Só por evolução"
        return f"{f[0]}º ao {f[1]}º andar" if f[0] != f[1] else f"{f[0]}º andar"

    def line(u):
        out = []
        if u["id"] in before:
            b = before[u["id"]]
            out.append(f"evolui do {b['name']} no nível {b['evolveLevel'] or 20}")
        if u["evolvesInto"]:
            out.append(f"evolui para {names[int(u['evolvesInto'], 16)]} no nível {u['evolveLevel'] or 20}")
        return "; ".join(out).capitalize() or "—"

    def commands(u):
        return " · ".join([c for c in (u["command"], u["learned"] and u["learned"] + " (nível 40)") if c]) or "—"

    book = Workbook()
    ws = book.active
    ws.title = "Resumo"
    title(ws, "Monstros de Tao's Adventure no remake",
          f"{len(units)} monstros: {len(units) - 1} que podem ser familiares e o chefe Dogura Chaos. PM e sorte são iguais em todos os níveis. Magia secreta: aprendida por fusão.")
    rows = []
    for u in units:
        first, last = u["rows"][0], u["rows"][98]
        egg = floors.get(str(u["id"]), [0, 0, 0, 0])[3]
        extra = PASSIVES.get(u["id"]) or NOTES.get(u["id"]) or "—"
        rows.append([u["name"], ELEMENT[u["element"]], where(u), line(u), "Sim" if egg else "Não", spell(u["spell"]), spell(u["hidden"]),
                     commands(u), u["traits"].replace("Nenhum", "—"), extra, first[2], first[6], *(x for k in (1, 3, 4, 5) for x in (first[k], last[k]))])
    header = ["Monstro", "Elemento inicial", "Onde aparece", "Evolução", "Tem ovo", "Magia inicial", "Magia secreta", "Comando especial", "Trait",
              "Outras características", "PM", "Sorte", "PV nv 1", "PV nv 99", "ATQ nv 1", "ATQ nv 99", "DEF nv 1", "DEF nv 99", "AGI nv 1", "AGI nv 99"]
    table(ws, header, rows, [16, 11, 18, 28, 8, 19, 19, 24, 20, 38] + [8] * 10, 4, [((1, 2), TINT[u["element"]]) for u in units])
    ws.freeze_panes = "B5"
    ws.auto_filter.ref = f"A4:{get_column_letter(len(header))}{4 + len(rows)}"

    ws = book.create_sheet("Magias e habilidades")
    title(ws, "Magias, comandos e traits", "Custos em PM no uso normal. Os traits também valem para Koh enquanto o familiar está ativo.")
    rows, fills = [], []
    for u in units:
        def add(kind, name, mp, reach, effect):
            rows.append([u["name"], kind, name, mp, reach, effect])
            fills.append(((1,), TINT[u["element"]]))
        for kind, s in (("Magia inicial", u["spell"]), ("Magia secreta (fusão)", u["hidden"])):
            if s:
                add(kind, s["name"], s["mp"], "—", s["effect"])
        for kind, c in (("Comando especial", u["command"]), ("Aprende no nível 40", u["learned"])):
            if c:
                add(kind, c, *COMMANDS[c])
        for t in u["traits"].split(", "):
            if t != "Nenhum":
                add("Trait", t, "—", "sempre ativo", TRAITS[t])
        if u["id"] in PASSIVES:
            add("Característica", "—", "—", "sempre ativo", PASSIVES[u["id"]])
        if u["id"] in NOTES:
            add("Chefe", "—", "—", "—", NOTES[u["id"]])
    table(ws, ["Monstro", "Tipo", "Nome", "PM", "Alcance", "Efeito"], rows, [16, 23, 22, 7, 30, 80], 4, fills)
    ws.freeze_panes = "A5"
    ws.auto_filter.ref = f"A4:F{4 + len(rows)}"

    # Uma folha por atributo: niveis nas linhas, monstros nas colunas.
    for k, name, text in ((1, "PV", "Pontos de vida"), (3, "ATQ", "Ataque"), (4, "DEF", "Defesa"), (5, "AGI", "Agilidade"), (7, "EXP dada", "Experiência dada ao ser derrotado")):
        ws = book.create_sheet(name)
        title(ws, f"{text} do nível 1 ao 99", "Valores calculados pelo jogo, sem itens nem sementes. O chefe Dogura Chaos luta com valores próprios (ver Resumo)."
              if k != 7 else "Experiência que o monstro selvagem concede em cada nível.")
        table(ws, ["Nível"] + [u["name"] for u in units], [[l + 1] + [u["rows"][l][k] for u in units] for l in range(99)], [7] + [11] * len(units), 4)
        for c, u in enumerate(units, 2):
            ws.cell(4, c).fill = PatternFill("solid", fgColor={1: "B5452C", 2: "2F6FB0", 4: "3F8A3A"}[u["element"]])
        ws.freeze_panes = "B5"

    ws = book.create_sheet("Status por monstro")
    title(ws, "Todos os atributos, nível a nível", "Use o filtro da coluna Monstro para ver um só.")
    table(ws, ["Monstro", "Nível", "PV", "PM", "ATQ", "DEF", "Agilidade", "Sorte", "EXP dada"],
          [[u["name"], *r] for u in units for r in u["rows"]], [18, 8, 8, 8, 8, 8, 11, 8, 11], 4)
    ws.freeze_panes = "A5"
    ws.auto_filter.ref = f"A4:I{4 + 99 * len(units)}"
    for sheet in book:
        sheet.page_setup.orientation, sheet.page_setup.fitToWidth, sheet.page_setup.fitToHeight = "landscape", 1, 0
        sheet.sheet_properties.pageSetUpPr.fitToPage = True
    out = PROJECT / "Documentation/TaosMonsters.xlsx"
    try:
        book.save(out)
    except PermissionError:                                       # aberta no Excel
        out = out.with_name("TaosMonsters (atualizada).xlsx")
        book.save(out)
    print(out, [(s.title, s.max_row, s.max_column) for s in book])


if __name__ == "__main__":
    main()
