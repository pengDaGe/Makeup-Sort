// 按 ?lang= 或系统语言只显示一种语言。脚本没运行时五种都显示，页面照样能读。
(function () {
  var sections = Array.prototype.slice.call(document.querySelectorAll("section[lang]"));
  var languages = sections.map(function (section) { return section.lang; });

  function match(tag) {
    tag = (tag || "").toLowerCase();
    if (tag.indexOf("zh") === 0) return "zh-Hans";
    return languages.find(function (language) { return tag.split("-")[0] === language; });
  }

  var asked = new URLSearchParams(location.search).get("lang");
  var current = [asked].concat(navigator.languages || []).map(match).find(Boolean) || "en";
  sections.forEach(function (section) { section.hidden = section.lang !== current; });
  document.documentElement.lang = current;
  document.title = document.querySelector("section:not([hidden]) h1").textContent + " · Makeup Sort";
  document.querySelectorAll("a[data-page]").forEach(function (link) {
    link.href = link.getAttribute("href") + "?lang=" + current;
  });
})();
