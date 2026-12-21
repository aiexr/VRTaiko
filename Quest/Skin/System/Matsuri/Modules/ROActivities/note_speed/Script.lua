local ui = require("harbor")
local notes, time
function activate(chart)
    ui.load()
    notes, time = {}, 0
    for ms,kind in chart:gmatch("(%d+):(%d+)") do
        notes[#notes+1] = {ms=tonumber(ms), kind=tonumber(kind)}
    end
end

function draw(percent, row, failed)
    ui.sprite("Panel",640,360,890,670)
    ui.row(640,122,740,"Note speed",row == 0,"<   "..percent.."%   >")
    local root = "5_Game/Notes Skin (Taiko)/1/"
    ui.sprite(root.."HitCircle",374,258,93)
    local image = ui.image(root.."Notes")
    image:SetScale(.7,.7)
    if #notes > 0 then
        time = (time + fps.deltaTime*1000) % 4000
        for _,note in ipairs(notes) do
            local x = 374+(note.ms-notes[1].ms+750-time)*.004*percent
            if x >= 325 and x <= 980 then
                image:DrawRectAtAnchor(x,258,note.kind*130,0,130,130,"center")
            end
        end
    end
    ui.row(640,388,740,"Set for this map",row == 1)
    ui.row(640,478,740,"Set for all maps",row == 2)
    ui.text(failed and "Could not save" or "B   Cancel",640,584,26,ui.white)
end
