export function install() {
  const define = function () {};
  define.amd = { fake: true };
  define.__bheFake = true;
  const require = function () {};
  require.__bheFake = true;
  require.config = function () {};
  window.define = define;
  window.require = require;
  return true;
}
