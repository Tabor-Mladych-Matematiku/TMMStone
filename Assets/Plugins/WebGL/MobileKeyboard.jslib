mergeInto(LibraryManager.library, {
  TMMIsMobileBrowser: function () {
    return window.matchMedia("(pointer: coarse)").matches ? 1 : 0;
  },

  TMMOpenMobileKeyboard: function (textPtr, characterLimit) {

    var overlay = document.getElementById("tmm-mobile-keyboard");
    if (!overlay) {
      overlay = document.createElement("div");
      overlay.id = "tmm-mobile-keyboard";
      overlay.style.cssText = "position:fixed;inset:0;z-index:2147483647;display:flex;align-items:flex-start;justify-content:center;padding:16px;box-sizing:border-box;background:#0009";
      var panel = document.createElement("div");
      panel.style.cssText = "display:flex;gap:8px;width:min(100%,520px);padding:10px;box-sizing:border-box;background:#182331;border-radius:8px";
      var input = document.createElement("input");
      input.type = "text";
      input.autocomplete = "off";
      input.style.cssText = "flex:1;min-width:0;font:20px sans-serif;padding:10px;border-radius:4px";
      input.addEventListener("input", function () {
        SendMessage("MobileWebGLKeyboard", "SetText", input.value);
      });
      input.addEventListener("keydown", function (event) {
        if (event.key === "Enter") {
          event.preventDefault();
          overlay.style.display = "none";
          SendMessage("MobileWebGLKeyboard", "FinishEditing");
        }
      });
      var done = document.createElement("button");
      done.type = "button";
      done.textContent = "Done";
      done.style.cssText = "font:18px sans-serif;padding:8px 14px";
      done.addEventListener("click", function () {
        overlay.style.display = "none";
        SendMessage("MobileWebGLKeyboard", "FinishEditing");
      });
      panel.appendChild(input);
      panel.appendChild(done);
      overlay.appendChild(panel);
      document.body.appendChild(overlay);
    }

    var input = overlay.querySelector("input");
    input.value = UTF8ToString(textPtr);
    input.maxLength = characterLimit > 0 ? characterLimit : 524288;
    overlay.style.display = "flex";
    input.focus();
    input.select();
  },

  TMMCloseMobileKeyboard: function () {
    var overlay = document.getElementById("tmm-mobile-keyboard");
    if (overlay) overlay.remove();
  }
});
