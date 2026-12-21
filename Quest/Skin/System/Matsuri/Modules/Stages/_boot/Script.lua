local ui = require("harbor")
local elapsed
function activate()
    ui.load()
    elapsed = 0
    ui.sound("Game start")
end
function update()
    elapsed = elapsed + fps.deltaTime
    if elapsed > 1.3 or ui.confirm() then return Exit("title") end
end
function draw()
    ui.backdrop()
    ui.sprite("Panel", 330, 360, 660, 720)
    ui.text("VRTaiko", 324, 335, 82, ui.white, 526)
    ui.text("Powered by OpenTaiko", 324, 434, 24, ui.blue)
end
