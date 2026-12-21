local ui = require("harbor")
local result, elapsed
function activate(info)
    ui.load()
    result, elapsed = info, 0
end
function draw()
    ui.backdrop()
    ui.sprite("Panel", 390, 355, 640, 669)
    local status = {"Finished", "Assisted", "Clear", "Full combo", "Perfect"}
    ui.text(result.Title, 390, 105, 32, ui.white, 530)
    ui.text(status[result:GetClearType(0)+1], 390, 176, 40, ui.gold)
    elapsed = math.min(1, elapsed + fps.deltaTime*1.7)
    ui.text(math.floor(result:GetScore(0)*(1-(1-elapsed)^3)), 390, 257, 65)
    local numbers = {result:GetGoodCount(0), result:GetOkCount(0), result:GetBadCount(0), result:GetMaxCombo(0)}
    for i, name in ipairs({"Good","OK","Miss","Best combo"}) do
        ui.text(name, 145, 294+i*57, 26, ui.blue, 310, "left")
        ui.text(numbers[i], 631, 294+i*57, 30, ui.white, 155, "right")
    end
    ui.text("A   Continue", 390, 586, 25, ui.gold)
end
