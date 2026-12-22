"""Render the project's Android drum vector for the desktop and phone icon tools."""
from io import BytesIO
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

from PIL import Image

root = Path(__file__).resolve().parent.parent
vector = ET.parse(root / 'Quest/res/drawable/drum.xml').getroot()
svg = ET.Element("svg", xmlns="http://www.w3.org/2000/svg", viewBox="0 0 108 108")
attrs = {"pathData": "d", "fillColor": "fill", "strokeColor": "stroke",
         "strokeWidth": "stroke-width", "strokeLineCap": "stroke-linecap"}
for item in vector:
    fields = {attrs[key.split('}')[-1]]: value for key, value in item.attrib.items()}
    fields.setdefault("fill", "none")
    ET.SubElement(svg, "path", fields)
png = subprocess.check_output(["rsvg-convert", "-w", "1024"], input=ET.tostring(svg))
icon = Image.open(BytesIO(png))
for path in ["OpenTaiko/OpenTaiko.ico", "OpenTaiko/docs/media/favicon.ico"]:
    icon.save(root / path, sizes=[(n, n) for n in (16, 24, 32, 48, 64, 128, 256)])
subprocess.run(["python3", str(root / "OpenTaiko.Android/scripts/make-appicons.py")], check=True)
