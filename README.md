# SubFrenzy

**Track your FFXIV Submarine Gil & Salvaged Accessories automatically — by day, month, year, and character.**

Designed to work seamlessly alongside **AutoRetainer** (including **Multi-Mode** across all your alts), **SubFrenzy** passively detects every Submarine Salvaged Jewelry drop entering your inventory, logs it with exact calendar date and character identity, and presents interactive bar charts and detailed tables in a clean **EN / PT-BR** interface.

---

## Tracked Salvaged Items (All 8)

| Item | Item ID | NPC Vendor Value |
| :--- | :---: | :---: |
| **Salvaged Ring** | `22500` | 8,000 gil |
| **Salvaged Bracelet** | `22501` | 9,000 gil |
| **Salvaged Earring** | `22502` | 10,000 gil |
| **Salvaged Necklace** | `22503` | 13,000 gil |
| **Extravagant Salvaged Ring** | `22504` | 27,000 gil |
| **Extravagant Salvaged Bracelet** | `22505` | 28,500 gil |
| **Extravagant Salvaged Earring** | `22506` | 30,000 gil |
| **Extravagant Salvaged Necklace** | `22507` | 34,500 gil |

---

## Features

- **100% Automatic & AutoRetainer-Friendly:** Passive inventory delta tracking per character (`LocalContentId` + `Name @ World`). Zero interference with AutoRetainer loops.
- **Smart False-Positive Guard:** Automatically ignores transfers from Retainers, Free Company Chest, Chocobo Saddlebag, Trade, Mail, and initial bag contents on login/zone change.
- **Interactive Bar Charts:** Daily Gil chart (`7d / 14d / 30d`) and 12-Month Gil chart with hover tooltips.
- **Complete Reports:** Overview KPIs (Today, This Month, This Year, All-Time, Daily Average & Monthly Projection), Daily Table with all 8 item columns, Monthly & Yearly summaries, and Character Ranking.
- **Bilingual UI (EN / PT-BR):** Instant one-click switch in the top bar.

---

## Installation (Dalamud Custom Repository)

Add the unified **n0way02** Dalamud repository in `/xlsettings` → **Experimental** → **Custom Plugin Repositories**:

```text
https://raw.githubusercontent.com/n0way02/DalamudPlugins/main/pluginmaster.json
```

Then open `/xlplugins`, search for **SubFrenzy**, and install!

---

## Commands

- `/subfrenzy` or `/sf` — Open/close the SubFrenzy window.
