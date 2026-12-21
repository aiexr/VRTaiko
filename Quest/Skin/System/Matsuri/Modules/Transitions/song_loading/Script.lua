local ui = require("harbor")
FADE_OUT_SECONDS, FADE_IN_SECONDS = 0.16, 0.18
function onStart() ui.load() end
function fadeOut(t) ui.curtain(t) end

function loading(progress, elapsed)
    fadeOut(1)
    local song = SONGMOUNT:ChosenSongNode()
    ui.text(song and song.Title or "Loading", 640, 303, 44, ui.white, 990)
    local meter = ui.image("Light")
    ui.sprite("Row", 640, 411, 720, 17)
    if progress > 0 then
        meter:SetColor(ui.blue)
        ui.sprite("Light", 290+350*progress, 411, 700*progress, 8)
    end
end

function fadeIn(t) fadeOut(1-t) end
