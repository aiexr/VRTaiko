local ui = require("harbor")
local rows
function activate(_, items)
    ui.load()
    rows = {}
    for name in items:gmatch("[^\r\n]+") do rows[#rows+1] = name end
end
function draw(selected)
    ui.sprite("Panel", 640, 361, 586, 190+#rows*78)
    ui.text("Paused", 640, 330-#rows*39, 32, ui.gold)
    for i,name in ipairs(rows) do
        ui.row(640, 351+(i-#rows/2)*78, 498, name, i-1 == selected)
    end
end
