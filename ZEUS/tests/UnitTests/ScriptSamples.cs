namespace Zeus.UnitTests;

internal static class ScriptSamples
{
    public const string Legit = """
        // Remapeamento, alternância e combo de emote
        define TOGGLE_BTN = PS4_SHARE;
        int crouch_toggle = FALSE;
        int hold_time = 250;
        int move_scale = 80;
        remap PS4_CROSS -> PS4_CIRCLE;

        main {
            if (event_press(TOGGLE_BTN)) {
                crouch_toggle = !crouch_toggle;
            }
            if (crouch_toggle) {
                set_val(PS4_R3, 100);
            }
            if (get_val(PS4_TRIANGLE) && get_ptime(PS4_TRIANGLE) > hold_time) {
                combo_run(Wave);
            }
            set_val(PS4_LX, get_val(PS4_LX) * move_scale / 100);
        }

        combo Wave {
            set_val(PS4_UP, 100);
            wait(100);
            set_val(PS4_DOWN, 100);
            wait(100);
        }
        """;

    public const string AntiRecoil = """
        int recoil = 25;
        main {
            if (get_val(PS4_L2) && get_val(PS4_R2)) {
                set_val(PS4_RY, get_val(PS4_RY) + recoil);
            }
        }
        """;

    public const string RapidFire = """
        main {
            if (get_val(XB1_RT)) combo_run(Rapid);
        }
        combo Rapid {
            set_val(XB1_RT, 100);
            wait(40);
            set_val(XB1_RT, 0);
            wait(40);
        }
        """;

    public const string DropShotViaAliasAndVariable = """
        define FIRE = PS4_R1;
        int firing;
        main {
            if (get_val(FIRE)) firing = TRUE; else firing = FALSE;
            if (firing) set_val(PS4_CIRCLE, 100);
        }
        """;

    public const string AdsSensitivity = """
        int ads_sens = 80;
        main {
            if (get_val(PS4_L2)) sensitivity(PS4_RX, NOT_USE, ads_sens);
        }
        """;

    public const string HardwareAndUnknown = """
        main {
            set_led(LED_1, 1);
            foo_bar(3);
            set_val(PS4_CROSS, 100);
        }
        """;

    public const string Parameters = """
        int mode = 0;
        int speed = 30;
        int enabled = TRUE;
        int counter;
        main {
            if (speed > 90) speed = 90;
            if (speed < 10) speed = 10;
            if (mode == 0) set_val(PS4_UP, speed);
            if (mode == 1) set_val(PS4_DOWN, speed);
            if (mode == 2) set_val(PS4_LEFT, speed);
            if (enabled) counter = counter + 1;
        }
        """;

    public const string Lua = """
        -- configuração
        local sensitivity = 1.5
        local enabled = true
        local name = "perfil"
        local json = require("json")

        local function scale(v, k)
          if v > 0 then
            return v * k
          elseif v < 0 then
            return -v * k
          else
            return 0
          end
        end

        function M.apply(state)
          for i = 1, 10 do
            state[i] = scale(state[i], sensitivity)
          end
        end
        """;

    public const string Js = """
        import { clamp } from './math.js';
        const deadzone = 0.15;
        let invertY = false;
        function applyDeadzone(v, dz = deadzone) {
          if (Math.abs(v) < dz) { return 0; }
          return v;
        }
        const curve = (x) => x * x;
        class Ignored { method() {} }
        """;
}
