from playwright.sync_api import sync_playwright
from pathlib import Path
import json, os
with sync_playwright() as p:
 b=p.chromium.launch(executable_path='/usr/bin/google-chrome')
 page=b.new_page()
 page.on('pageerror',lambda e: print(e))
 page.goto(Path('site/index.html').resolve().as_uri())
 release=json.loads(Path("site/release.json").read_text())
 assert release['revision']==os.environ['GITHUB_SHA']==page.locator('meta[name="revision"]').get_attribute('content')
 assert release['installer']['hashes']['PhongThuAm-Setup-x64.exe']==page.locator('.hash code').text_content()
 assert release['version'] in page.locator('.copy .eyebrow').inner_text()
 assert 'INSTALLER_SIZE' not in page.content() and 'PAYLOAD_SIZE' not in page.content()
 page.evaluate("document.fonts.ready"); assert page.evaluate("document.fonts.check('16px Lora')")
 for width in [320,390,768,820,1280,1440]:
  page.set_viewport_size(dict(width=width,height=880))
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),width
  if width==1280:page.screenshot(path='desktop.png')
  if width==390:page.screenshot(path='mobile.png')
  assert page.locator('#download svg').is_visible()
  assert page.locator('#download').get_attribute('href') == './PhongThuAm-Setup-x64.exe'
  assert page.locator('#download').get_attribute('download') == 'PhongThuAm-Setup-x64.exe'
  assert 'đăng nhập GitHub' not in page.locator('body').inner_text()
  assert not page.locator('aside').count()
 page.locator('.actions .button').click()
 page.wait_for_function("location.hash === '#cai-dat' && document.querySelector('#cai-dat').getBoundingClientRect().top < innerHeight",timeout=5000)
 page.locator('#download').scroll_into_view_if_needed()
 page.locator('#cai-dat').screenshot(path='install.png')
 for t in ['story','book','talk']:
  page.select_option('select',t)
  page.click('button')
  page.wait_for_selector('.playing',timeout=3000)
  page.wait_for_function("document.querySelector('audio').currentTime>0",timeout=5000)
  page.click('button')
 assert Path('site/PhongThuAm-Setup-x64.exe').is_file()
 assert Path('site/SHA256.txt').read_text().split()[0] == page.locator('.hash code').text_content()
 page.click('.faq summary:first-of-type')
 assert page.locator('.faq details[open]').count()==1
 assert page.evaluate('Array.from(document.links).filter(a=>a.hash && a.href.startsWith("file:")).every(a=>document.querySelector(a.hash))')
 print('ok')
