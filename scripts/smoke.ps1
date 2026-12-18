param([string]$Base = "http://localhost:8080")
Add-Type -AssemblyName System.Net.Http
$h = New-Object System.Net.Http.HttpClientHandler
$h.AllowAutoRedirect = $false
$c = New-Object System.Net.Http.HttpClient($h)
$script:fail = 0

function Check($path, $expected) {
  $code = [int]$c.GetAsync("$Base$path").GetAwaiter().GetResult().StatusCode
  if ($expected -contains $code) { "PASS  $path -> $code" }
  else { "FAIL  $path -> $code (expected $($expected -join ' or '))"; $script:fail++ }
}

Check "/health"            @(200)
Check "/"                  @(200)
Check "/fixtures"          @(200)
Check "/results"           @(200)
Check "/login"             @(200)
Check "/register-team"     @(200)
# Protected pages must NOT be open to anonymous visitors
Check "/admin/dashboard"   @(302, 401, 403)
Check "/worker/matches"    @(302, 401, 403)
Check "/coach/lineup"      @(302, 401, 403)
Check "/my-team"           @(302, 401, 403)

$body = $c.GetStringAsync("$Base/health").GetAwaiter().GetResult()
"health body: $body"
if ($script:fail -gt 0) { "$($script:fail) check(s) FAILED"; exit 1 } else { "All smoke checks passed" }
