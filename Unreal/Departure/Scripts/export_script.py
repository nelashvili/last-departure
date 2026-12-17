"""Export every dialogue line from the Unity reference (Veyra/Assets/Vista/Script.cs) to Data/Lines.csv.

The CSV imports as an Unreal DataTable of FDepartureLine (Source/Departure/Story/DepartureLine.h):
Name (line id, also the voice file id), Speaker, Text, Voiced. Run with any Python 3:
    python3 Unreal/Departure/Scripts/export_script.py
Once the Unity project is deleted, Lines.csv becomes the source of truth and this script goes with it.
"""
import csv,re
from pathlib import Path
root=Path(__file__).resolve().parents[3]
src=(root/'Veyra/Assets/Vista/Script.cs').read_text(encoding='utf-8')
rows=re.findall(r'new Line\("((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)"\)',src)
out=root/'Unreal/Departure/Data/Lines.csv'
with out.open('w',newline='',encoding='utf-8') as f:
    w=csv.writer(f,quoting=csv.QUOTE_ALL)
    w.writerow(['Name','Speaker','Text','Voiced'])
    for i,who,text in rows:
        text=text.replace('\\n','\n').replace('\\"','"')
        w.writerow([i,who,text,'False' if i.startswith('nar_') else 'True'])
print(len(rows),'lines ->',out.relative_to(root))
