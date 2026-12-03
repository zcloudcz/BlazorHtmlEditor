const target = new URL(self.location.href).searchParams.get('url');
if (target && /^https:\/\/[^\s]+\.js$/i.test(target)) {
  importScripts(target);
}
