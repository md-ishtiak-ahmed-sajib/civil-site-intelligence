[CmdletBinding()]
param(
    [string]$OutputPath = "THIRD_PARTY_NOTICES.md"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$resolvedOutputPath = Join-Path $repositoryRoot $OutputPath
$noticeArtifacts = @{}

function Escape-MarkdownCell {
    param([AllowNull()][string]$Value)

    if ([string]::IsNullOrWhiteSpace($Value)) {
        return "N/A"
    }

    return (($Value -replace '\|', '\|') -replace '\r?\n', ' ')
}

function Add-NoticeArtifact {
    param(
        [Parameter(Mandatory)][string]$Component,
        [Parameter(Mandatory)][string]$ArtifactPath
    )

    if (-not (Test-Path -LiteralPath $ArtifactPath -PathType Leaf)) {
        return
    }

    $content = Get-Content -LiteralPath $ArtifactPath -Raw -Encoding UTF8
    if ([string]::IsNullOrWhiteSpace($content)) {
        return
    }

    Add-NoticeContent -Component $Component -Content $content
}

function Add-NoticeContent {
    param(
        [Parameter(Mandatory)][string]$Component,
        [Parameter(Mandatory)][string]$Content
    )

    $plainText = $Content.Replace("`r`n", "`n").Replace("`r", "`n").Replace("`0", "")
    $normalized = ((@($plainText -split "`n" | ForEach-Object { $_.TrimEnd() }) -join "`n").Trim())
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($normalized)
    $sha256 = [System.Security.Cryptography.SHA256]::Create()
    try {
        $hashBytes = $sha256.ComputeHash($bytes)
    }
    finally {
        $sha256.Dispose()
    }
    $hash = ([BitConverter]::ToString($hashBytes) -replace '-', '').ToLowerInvariant()

    if (-not $noticeArtifacts.ContainsKey($hash)) {
        $noticeArtifacts[$hash] = [ordered]@{
            Content = $normalized
            Components = [System.Collections.Generic.SortedSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
        }
    }

    [void]$noticeArtifacts[$hash].Components.Add($Component)
}

function Get-LicenseFiles {
    param(
        [Parameter(Mandatory)][string]$PackagePath,
        [switch]$Recurse
    )

    if (-not (Test-Path -LiteralPath $PackagePath -PathType Container)) {
        return @()
    }

    $parameters = @{
        LiteralPath = $PackagePath
        File = $true
    }
    if ($Recurse) {
        $parameters.Recurse = $true
    }

    return @(Get-ChildItem @parameters | Where-Object {
        $_.Name -match '^(license|licence|copying|notice|thirdpartynotices?)(\.|$)'
    })
}

function Test-ComponentHasNotice {
    param([Parameter(Mandatory)][string]$Component)

    foreach ($artifact in $noticeArtifacts.Values) {
        if ($artifact.Components.Contains($Component)) {
            return $true
        }
    }

    return $false
}

Push-Location $repositoryRoot
try {
    $pnpmJson = pnpm licenses list --prod --json
    if ($LASTEXITCODE -ne 0) {
        throw "pnpm production-license discovery failed."
    }

    $pnpmLicenses = $pnpmJson | ConvertFrom-Json
    $javascriptPackages = [System.Collections.Generic.List[object]]::new()

    foreach ($licenseGroup in $pnpmLicenses.PSObject.Properties) {
        foreach ($package in @($licenseGroup.Value)) {
            for ($index = 0; $index -lt $package.versions.Count; $index++) {
                $version = [string]$package.versions[$index]
                $packagePath = if ($index -lt $package.paths.Count) { [string]$package.paths[$index] } else { $null }
                $component = "$($package.name)@$version"
                $homepage = if ($package.PSObject.Properties.Name -contains "homepage") { [string]$package.homepage } else { "" }
                $author = if ($package.PSObject.Properties.Name -contains "author") { [string]$package.author } else { "" }

                if ($packagePath) {
                    $manifestPath = Join-Path $packagePath "package.json"
                    if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
                        $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
                        if ([string]::IsNullOrWhiteSpace($homepage) -and $manifest.PSObject.Properties.Name -contains "homepage") {
                            $homepage = [string]$manifest.homepage
                        }
                        if ([string]::IsNullOrWhiteSpace($homepage) -and $manifest.PSObject.Properties.Name -contains "repository" -and $null -ne $manifest.repository) {
                            if ($manifest.repository -is [string]) {
                                $homepage = [string]$manifest.repository
                            } elseif ($manifest.repository.PSObject.Properties.Name -contains "url") {
                                $homepage = [string]$manifest.repository.url
                            }
                            $homepage = $homepage -replace '^git\+', '' -replace '\.git$', ''
                        }
                        if ([string]::IsNullOrWhiteSpace($author) -and $manifest.PSObject.Properties.Name -contains "author" -and $null -ne $manifest.author) {
                            if ($manifest.author -is [string]) {
                                $author = [string]$manifest.author
                            } elseif ($manifest.author.PSObject.Properties.Name -contains "name") {
                                $author = [string]$manifest.author.name
                            }
                        }
                    }
                }
                if ([string]::IsNullOrWhiteSpace($homepage) -and [string]$package.name -eq "azure-maps-control") {
                    $homepage = "https://learn.microsoft.com/azure/azure-maps/"
                }
                if ([string]::IsNullOrWhiteSpace($homepage)) {
                    $homepage = "https://www.npmjs.com/package/$($package.name)/v/$version"
                }

                $javascriptPackages.Add([pscustomobject]@{
                    Name = [string]$package.name
                    Version = $version
                    License = [string]$package.license
                    ProjectUrl = $homepage
                    CopyrightOrAuthor = $author
                })

                if ($packagePath) {
                    foreach ($artifact in Get-LicenseFiles -PackagePath $packagePath) {
                        Add-NoticeArtifact -Component $component -ArtifactPath $artifact.FullName
                    }
                }
            }
        }
    }

    # These packages declare MIT in their package metadata but omit the
    # repository license/notice files from the published npm tarball. Preserve
    # the upstream repository texts here so the generated distribution notice
    # is complete and reproducible without a network call.
    $mitPermissionText = @'
Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
'@
    $fluentPackages = @($javascriptPackages | Where-Object Name -eq "@fluentui/react-icons")
    if ($fluentPackages.Count -gt 0) {
        $fluentLicense = "MIT License`n`nCopyright (c) 2020 Microsoft Corporation`n`n$mitPermissionText"
        $fluentNotice = @'
This project uses third party material from the projects listed below. The original copyright notice and the license under which Microsoft received such Third Party OSS, are set forth below. Such licenses and notices are provided for informational purposes only. Microsoft licenses the Third Party OSS to you under the licensing terms for the Microsoft product or service. Microsoft reserves all other rights not expressly granted under this agreement, whether by implication, estoppel or otherwise.
------------

replace

Copyright (c) 2020 Alessandro Maclaine

Provided for Informational Purposes Only

MIT License
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the Software), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

------------

avocado
Copyright (c) 2020 Alex Lockwood

Provided for Informational Purposes Only

MIT License
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the Software), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

------------

yargs

Copyright (c) 2020 yargs
Provided for Informational Purposes Only

MIT License

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the Software), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

------------
'@
        foreach ($package in $fluentPackages) {
            $component = "$($package.Name)@$($package.Version)"
            Add-NoticeContent -Component $component -Content $fluentLicense
            Add-NoticeContent -Component $component -Content $fluentNotice
        }
    }
    $emblaLicense = "MIT License`n`nCopyright (c) David Jerleke.`n`n$mitPermissionText"
    foreach ($package in @($javascriptPackages | Where-Object Name -in @("embla-carousel", "embla-carousel-autoplay", "embla-carousel-fade"))) {
        Add-NoticeContent -Component "$($package.Name)@$($package.Version)" -Content $emblaLicense
    }

    $runtimeProjects = @(
        "apps/api/CivilSite.Api.csproj",
        "apps/worker/CivilSite.Worker.csproj",
        "tools/CivilSite.FdotIngest/CivilSite.FdotIngest.csproj",
        "tools/CivilSite.NbiIngest/CivilSite.NbiIngest.csproj",
        "tools/CivilSite.DbMigrate/CivilSite.DbMigrate.csproj",
        "tools/CivilSite.ReleaseOps/CivilSite.ReleaseOps.csproj"
    )
    $dotnetPackagesByKey = @{}

    foreach ($project in $runtimeProjects) {
        dotnet restore $project --nologo --verbosity quiet | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet restore failed for $project."
        }

        $projectDirectory = Split-Path -Parent (Join-Path $repositoryRoot $project)
        $assetsPath = Join-Path $projectDirectory "obj/project.assets.json"
        $assets = Get-Content -LiteralPath $assetsPath -Raw -Encoding UTF8 | ConvertFrom-Json
        $target = $assets.targets.PSObject.Properties | Select-Object -First 1
        $packageFolder = [string]($assets.packageFolders.PSObject.Properties | Select-Object -First 1).Name

        foreach ($libraryProperty in $target.Value.PSObject.Properties) {
            $libraryKey = [string]$libraryProperty.Name
            if (-not $assets.libraries.PSObject.Properties.Name.Contains($libraryKey)) {
                continue
            }

            $libraryMetadata = $assets.libraries.$libraryKey
            if ([string]$libraryMetadata.type -ne "package") {
                continue
            }

            $runtimeMetadata = $libraryProperty.Value
            $runtimeProperties = @($runtimeMetadata.PSObject.Properties.Name)
            if (-not ($runtimeProperties -contains "runtime" -or
                      $runtimeProperties -contains "runtimeTargets" -or
                      $runtimeProperties -contains "native" -or
                      $runtimeProperties -contains "resources")) {
                continue
            }

            $separatorIndex = $libraryKey.LastIndexOf('/')
            $packageId = $libraryKey.Substring(0, $separatorIndex)
            $packageVersion = $libraryKey.Substring($separatorIndex + 1)
            $dedupeKey = "$($packageId.ToLowerInvariant())/$packageVersion"
            if ($dotnetPackagesByKey.ContainsKey($dedupeKey)) {
                continue
            }

            $packagePath = Join-Path $packageFolder (Join-Path $packageId.ToLowerInvariant() $packageVersion.ToLowerInvariant())
            $nuspecPath = Get-ChildItem -LiteralPath $packagePath -Filter "*.nuspec" -File | Select-Object -First 1
            $license = "See package metadata"
            $projectUrl = "https://www.nuget.org/packages/$packageId/$packageVersion"
            $copyrightOrAuthor = ""

            if ($nuspecPath) {
                [xml]$nuspec = Get-Content -LiteralPath $nuspecPath.FullName -Raw -Encoding UTF8
                $metadata = $nuspec.package.metadata
                $licenseNode = $metadata.SelectSingleNode("*[local-name()='license']")
                $licenseUrlNode = $metadata.SelectSingleNode("*[local-name()='licenseUrl']")
                $projectUrlNode = $metadata.SelectSingleNode("*[local-name()='projectUrl']")
                $copyrightNode = $metadata.SelectSingleNode("*[local-name()='copyright']")
                $authorsNode = $metadata.SelectSingleNode("*[local-name()='authors']")
                if ($licenseNode) {
                    $license = [string]$licenseNode.InnerText
                    if ([string]$licenseNode.GetAttribute("type") -eq "file") {
                        $declaredLicensePath = Join-Path $packagePath $license
                        if (Test-Path -LiteralPath $declaredLicensePath -PathType Leaf) {
                            $declaredLicenseText = Get-Content -LiteralPath $declaredLicensePath -Raw -Encoding UTF8
                            if ($declaredLicenseText -match 'Apache License\s+Version 2\.0') {
                                $license = "Apache-2.0"
                            }
                            elseif ($declaredLicenseText -match 'Permission is hereby granted, free of charge') {
                                $license = "MIT"
                            }
                            else {
                                $license = "Package license file: $license"
                            }
                        }
                    }
                } elseif ($licenseUrlNode) {
                    $license = [string]$licenseUrlNode.InnerText
                }
                if ($projectUrlNode) {
                    $projectUrl = [string]$projectUrlNode.InnerText
                }
                if ($copyrightNode) {
                    $copyrightOrAuthor = [string]$copyrightNode.InnerText
                } elseif ($authorsNode) {
                    $copyrightOrAuthor = [string]$authorsNode.InnerText
                }
            }

            $dotnetPackagesByKey[$dedupeKey] = [pscustomobject]@{
                Name = $packageId
                Version = $packageVersion
                License = $license
                ProjectUrl = $projectUrl
                CopyrightOrAuthor = $copyrightOrAuthor
            }

            $component = "$packageId@$packageVersion"
            foreach ($artifact in Get-LicenseFiles -PackagePath $packagePath -Recurse) {
                Add-NoticeArtifact -Component $component -ArtifactPath $artifact.FullName
            }
        }
    }

    # NuGet packages commonly carry only an SPDX expression in the nuspec.
    # Supply the corresponding text for runtime packages that do not include a
    # license file in the nupkg. A newly encountered expression intentionally
    # fails generation so it receives explicit review.
    $apacheArtifactHash = @($noticeArtifacts.Keys | Sort-Object | Where-Object {
        $noticeArtifacts[$_].Content -match 'Apache License\s+Version 2\.0, January 2004'
    } | Select-Object -First 1)
    $bsdThreeClauseText = @'
Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.
3. Neither the name of the copyright holder nor the names of its contributors
   may be used to endorse or promote products derived from this software without
   specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR
ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON
ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
'@
    $postgresqlLicenseText = @'
Copyright (c) 2002-2025, Npgsql

Permission to use, copy, modify, and distribute this software and its
documentation for any purpose, without fee, and without a written agreement
is hereby granted, provided that the above copyright notice and this
paragraph and the following two paragraphs appear in all copies.
IN NO EVENT SHALL NPGSQL BE LIABLE TO ANY PARTY FOR DIRECT, INDIRECT,
SPECIAL, INCIDENTAL, OR CONSEQUENTIAL DAMAGES, INCLUDING LOST PROFITS,
ARISING OUT OF THE USE OF THIS SOFTWARE AND ITS DOCUMENTATION, EVEN IF
Npgsql HAS BEEN ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
NPGSQL SPECIFICALLY DISCLAIMS ANY WARRANTIES, INCLUDING, BUT NOT LIMITED
TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR
PURPOSE. THE SOFTWARE PROVIDED HEREUNDER IS ON AN "AS IS" BASIS, AND Npgsql
HAS NO OBLIGATIONS TO PROVIDE MAINTENANCE, SUPPORT, UPDATES, ENHANCEMENTS,
OR MODIFICATIONS.
'@

    foreach ($package in $dotnetPackagesByKey.Values) {
        $component = "$($package.Name)@$($package.Version)"
        if (Test-ComponentHasNotice -Component $component) {
            continue
        }

        $copyrightLine = if ([string]::IsNullOrWhiteSpace($package.CopyrightOrAuthor)) {
            "Copyright information is available at $($package.ProjectUrl)."
        } else {
            [string]$package.CopyrightOrAuthor
        }

        switch ([string]$package.License) {
            "MIT" {
                Add-NoticeContent -Component $component -Content "MIT License`n`n$copyrightLine`n`n$mitPermissionText"
            }
            "BSD-3-Clause" {
                Add-NoticeContent -Component $component -Content "BSD 3-Clause License`n`n$copyrightLine`n`n$bsdThreeClauseText"
            }
            "PostgreSQL" {
                Add-NoticeContent -Component $component -Content $postgresqlLicenseText
            }
            "Apache-2.0" {
                if ($apacheArtifactHash.Count -eq 0) {
                    throw "No package-supplied Apache-2.0 license text was found."
                }
                [void]$noticeArtifacts[$apacheArtifactHash[0]].Components.Add($component)
            }
            default {
                throw "No package-supplied notice or reviewed fallback exists for $component ($($package.License))."
            }
        }
    }

    $pdfDockerfilePath = Join-Path $repositoryRoot "apps/pdf-renderer/Dockerfile"
    $pdfDockerfile = Get-Content -LiteralPath $pdfDockerfilePath -Raw -Encoding UTF8
    $chromeVersionMatch = [regex]::Match($pdfDockerfile, '(?m)^ARG CHROME_VERSION=([^\r\n]+)$')
    $chromeChecksumMatch = [regex]::Match($pdfDockerfile, '(?m)^ARG CHROME_HEADLESS_SHELL_SHA256=([0-9a-fA-F]{64})$')
    if (-not $chromeVersionMatch.Success -or -not $chromeChecksumMatch.Success) {
        throw "The PDF renderer must pin the Chrome Headless Shell version and SHA-256 checksum."
    }

    $chromeRuntimeArtifact = [pscustomobject]@{
        Name = "Chrome Headless Shell"
        Version = $chromeVersionMatch.Groups[1].Value.Trim()
        License = "Multiple; bundled LICENSE.headless_shell retained in the container"
        ProjectUrl = "https://developer.chrome.com/docs/automation-and-testing/chrome-for-testing"
        Checksum = $chromeChecksumMatch.Groups[1].Value.ToLowerInvariant()
    }
    Add-NoticeContent -Component "$($chromeRuntimeArtifact.Name)@$($chromeRuntimeArtifact.Version)" -Content "The Chromium Project`n`nCopyright 2015 The Chromium Authors`n`n$bsdThreeClauseText"

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("# Third-Party Notices")
    $lines.Add("")
    $lines.Add("Civil Site Intelligence contains third-party software distributed under the licenses identified below. This inventory covers production dependencies resolved from ``pnpm-lock.yaml`` and runtime/native NuGet assets used by the API, worker, migration, import, and restricted release-operations containers. Test-, analyzer-, source-generation-, and build-only packages are excluded unless their code is redistributed in a production artifact.")
    $lines.Add("")
    $lines.Add("Generated: $((Get-Date).ToString('yyyy-MM-dd'))")
    $lines.Add("")
    $lines.Add("Regenerate after dependency changes with:")
    $lines.Add("")
    $lines.Add('```powershell')
    $lines.Add("powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-ThirdPartyNotices.ps1")
    $lines.Add('```')
    $lines.Add("")
    $lines.Add("This file is informational and does not replace the license text included with a component. Component authors retain all rights granted by their respective licenses.")
    $lines.Add("")
    $lines.Add("## JavaScript production dependencies")
    $lines.Add("")
    $lines.Add("| Package | Version | License | Project URL | Copyright/author metadata |")
    $lines.Add("|---|---:|---|---|---|")
    foreach ($package in $javascriptPackages | Sort-Object Name, Version -Unique) {
        $lines.Add("| $(Escape-MarkdownCell $package.Name) | $(Escape-MarkdownCell $package.Version) | $(Escape-MarkdownCell $package.License) | $(Escape-MarkdownCell $package.ProjectUrl) | $(Escape-MarkdownCell $package.CopyrightOrAuthor) |")
    }
    $lines.Add("")
    $lines.Add("## .NET runtime dependencies")
    $lines.Add("")
    $lines.Add("| Package | Version | License | Project URL | Copyright/author metadata |")
    $lines.Add("|---|---:|---|---|---|")
    foreach ($package in $dotnetPackagesByKey.Values | Sort-Object Name, Version) {
        $lines.Add("| $(Escape-MarkdownCell $package.Name) | $(Escape-MarkdownCell $package.Version) | $(Escape-MarkdownCell $package.License) | $(Escape-MarkdownCell $package.ProjectUrl) | $(Escape-MarkdownCell $package.CopyrightOrAuthor) |")
    }
    $lines.Add("")
    $lines.Add("## Container runtime artifacts")
    $lines.Add("")
    $lines.Add("| Component | Version | License/notice location | Project URL | SHA-256 |")
    $lines.Add("|---|---:|---|---|---|")
    $lines.Add("| $(Escape-MarkdownCell $chromeRuntimeArtifact.Name) | $(Escape-MarkdownCell $chromeRuntimeArtifact.Version) | $(Escape-MarkdownCell $chromeRuntimeArtifact.License) | $(Escape-MarkdownCell $chromeRuntimeArtifact.ProjectUrl) | ``$($chromeRuntimeArtifact.Checksum)`` |")
    $lines.Add("")
    $lines.Add("The renderer accepts only trusted, application-generated report HTML and blocks page network requests. The complete upstream ``LICENSE.headless_shell`` remains beside the executable in the private renderer container and must be included in every redistributed renderer image.")
    $lines.Add("")
    $lines.Add("## Package-supplied license and notice texts")
    $lines.Add("")
    $lines.Add("Identical texts are consolidated by SHA-256. The component list above each text identifies every package that supplied that exact artifact. The Azure Maps Web SDK ``license.txt`` and ``thirdpartynotices.txt`` are included in this section from the resolved production package. Non-text NUL terminators and line-ending whitespace are removed when source artifacts are rendered safely as Markdown.")

    foreach ($hash in $noticeArtifacts.Keys | Sort-Object) {
        $artifact = $noticeArtifacts[$hash]
        $components = @($artifact.Components) -join ", "
        $lines.Add("")
        $lines.Add("### Notice $($hash.Substring(0, 12))")
        $lines.Add("")
        $lines.Add("Components: $components")
        $lines.Add("")
        $lines.Add("SHA-256: ``$hash``")
        $lines.Add("")
        $lines.Add("~~~~text")
        $lines.Add([string]$artifact.Content)
        $lines.Add("~~~~")
    }

    $lines.Add("")
    $lines.Add("## Inventory limitations")
    $lines.Add("")
    $lines.Add("Package metadata and package-supplied files are the source of this generated inventory. Before every public release, the publisher must review newly introduced licenses, confirm all required notices are present, and obtain legal review when a license is unclear or incompatible with the proprietary application.")
    $lines.Add("")

    $output = (($lines -join "`n").TrimEnd() + "`n")
    [System.IO.File]::WriteAllText($resolvedOutputPath, $output, [System.Text.UTF8Encoding]::new($false))
}
finally {
    Pop-Location
}
