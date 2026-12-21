local ui = require("harbor")

function activate()
    ui.load("../../../../../../")
end

function draw(state)
    ui.backdrop()
    ui.sprite("Gauge", 845, 249, 810, 56)
    local bar = ui.image("Light")
    bar:SetScale(13/64,26/64)
    for i=1,50 do
        if i*2 <= state.gauge[0] then
            bar:SetColor(state.isClear[0] and ui.gold or ui.blue)
        else
            bar:SetColor(.25,.41,.47)
        end
        bar:Draw(456+(i-1)*15.6,239)
    end
end
