mergeInto(LibraryManager.library, {
  TMMIsMobileBrowser: function () {
    return window.matchMedia("(pointer: coarse)").matches ? 1 : 0;
  },

  TMMOpenMobileKeyboard: function (textPtr, characterLimit, inputTypePtr) {

    var overlay = document.getElementById("tmm-mobile-keyboard");
    if (!overlay) {
      overlay = document.createElement("div");
      overlay.id = "tmm-mobile-keyboard";
      overlay.style.cssText = "position:fixed;inset:0;z-index:2147483647;display:flex;align-items:flex-start;justify-content:center;padding:16px;box-sizing:border-box;background:#0009";
      var panel = document.createElement("div");
      panel.style.cssText = "display:flex;gap:8px;width:min(100%,520px);padding:10px;box-sizing:border-box;background:#182331;border-radius:8px";
      var input = document.createElement("input");
      input.autocomplete = "off";
      input.style.cssText = "flex:1;min-width:0;font:20px sans-serif;padding:10px;border-radius:4px";
      input.addEventListener("input", function () {
        SendMessage("MobileWebGLKeyboard", "SetText", input.value);
      });
      input.addEventListener("keydown", function (event) {
        if (event.key === "Enter") {
          event.preventDefault();
          SendMessage("MobileWebGLKeyboard", "FinishEditing");
        }
      });
      var done = document.createElement("button");
      done.type = "button";
      done.textContent = "Done";
      done.style.cssText = "font:18px sans-serif;padding:8px 14px";
      done.addEventListener("click", function () {
        SendMessage("MobileWebGLKeyboard", "FinishEditing");
      });
      panel.appendChild(input);
      panel.appendChild(done);
      overlay.appendChild(panel);
      document.body.appendChild(overlay);
    }

    var input = overlay.querySelector("input");
    input.type = UTF8ToString(inputTypePtr);
    input.value = UTF8ToString(textPtr);
    if (input.type === "password" && characterLimit === 0) {
      input.removeAttribute("maxlength");
    } else {
      input.maxLength = characterLimit > 0 ? characterLimit : 524288;
    }
    overlay.style.display = "flex";
    input.focus();
    if (input.type !== "email") input.select();
  },

  TMMCloseMobileKeyboard: function () {
    var overlay = document.getElementById("tmm-mobile-keyboard");
    if (overlay) {
      overlay.querySelector("input").value = "";
      overlay.remove();
    }
  }
});
