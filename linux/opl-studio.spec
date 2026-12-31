# Binary RPM for OPL Studio. Built by linux/build-rpm.sh, which runs
# `dotnet publish` (self-contained) first and passes the output as %%{publishdir}.

# Prebuilt .NET binaries: no debuginfo package
%global debug_package %{nil}
%global __provides_exclude_from ^%{_libdir}/opl-studio/.*$
# Diagnostics-only runtime library that would pull in lttng-ust
%global __requires_exclude ^(liblttng-ust|libmscordaccore)\\.so.*$

Name:           opl-studio
Version:        %{?pkgversion}%{!?pkgversion:1.4.0}
Release:        0.2.beta1%{?dist}
Summary:        OPL Studio library manager for Open PS2 Loader
Obsoletes:      ps2isomanager < 1.4.0-0.2.beta1
License:        MIT
URL:            https://github.com/RanndaLL0/opl-studio
ExclusiveArch:  x86_64 aarch64

# Loaded at runtime via dlopen, so RPM cannot detect them automatically
Requires:       libicu
Requires:       openssl-libs
Requires:       fontconfig
Requires:       libX11
Requires:       libICE
Requires:       libSM

%description
OPL Studio splits PS2 ISO files into the USBExtreme/OPL format, copies
smaller ISOs into the DVD/CD folders, manages ul.cfg entries and downloads
cover art, so games can be loaded from a USB drive on a real PS2.

%prep

%build

%install
install -d %{buildroot}%{_libdir}/%{name}
cp -a %{publishdir}/. %{buildroot}%{_libdir}/%{name}/

install -d %{buildroot}%{_bindir}
ln -s ../%{_lib}/%{name}/PS2IsoManager %{buildroot}%{_bindir}/%{name}

install -Dm644 %{_sourcedir}/linux/opl-studio.desktop \
    %{buildroot}%{_datadir}/applications/%{name}.desktop
install -Dm644 %{_sourcedir}/PS2IsoManager/app-icon.png \
    %{buildroot}%{_datadir}/icons/hicolor/256x256/apps/%{name}.png
install -Dm644 %{_sourcedir}/LICENSE %{buildroot}%{_licensedir}/%{name}/LICENSE

install -Dm644 %{_sourcedir}/linux/opl-studio.metainfo.xml %{buildroot}%{_datadir}/metainfo/io.github.ranndall0.OPLStudio.metainfo.xml

%files
%{_datadir}/metainfo/io.github.ranndall0.OPLStudio.metainfo.xml
%license %{_licensedir}/%{name}/LICENSE
%{_libdir}/%{name}/
%{_bindir}/%{name}
%{_datadir}/applications/%{name}.desktop
%{_datadir}/icons/hicolor/256x256/apps/%{name}.png

%changelog
* Thu Dec 31 2026 RanndaLL0 - 1.4.0-0.2.beta1
- First public beta under the OPL Studio name
* Thu Dec 31 2026 OPL Studio contributors - 1.4.0-0.1.beta
- Library diagnostics, batch imports and verified transfers
* Sat Oct 10 2026 RanndaLL0 - 1.0.0-1
- Linux port (Avalonia UI); first RPM release
