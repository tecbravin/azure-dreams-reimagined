# Tonka HD

21 poses /12 native clips /4 directions. Native source: {"slot": 24, "act_symbol": "F_act_tonka", "initializer_file_offset": "0x4d800", "tables": ["0x800d6824", "0x800d682c"], "clut_offset": 0, "packages": [6, 1]}.

Built-in imagegen redraw from original pose sheet in Master/Coppe HD painted style, retaining costume/colors/views. Facial details are an authored interpretation. Runtime overlay only `Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/tonka.png/.json`; original resources remain untouched. Native timing/grounding/source metadata preserved,432pxcells/3456x1296/160PPU.

Installation: Tools/install_tonka_pen_hd.py. Offline checks: Tools/check_tonka_pen_hd.py. Editor evidence: Validation/TonkaHD. Art, prompts, sources, hashes, GIF, individual PNGs and ZIP: ArtExperiments/TonkaHD/FullSheet-v1.

Existing actual spawn maps tonka through RetailResidentBanks.Apply; asset mode reload preserves renderer/state. No gameplay, dialogue or saved progress changes. Validation uses isolated inactive objects and GPU preview, never Play. Whole-scene review remains with owner.

Validation passed:384weighted frame selections,4mode switches,2legacybank guards, actual Apply/idempotent route,8GPUrenders with Classic/HD bounds <=2px. Offline21alpha/atlas/bounds/nativeclips/sourceSHA/ZIPCRC passed. Compile/currentConsole0errors/0warnings. No Play.
