set -e
ref=$1
cd "$ref"
mkdir -p consumer
cp benchmarks/V4PairedComparison/Release.cs consumer/
sed -n '/^<Project Sdk=/,/^<\/Project>$/p' benchmarks/V4PairedComparison/run.sh |sed 's|$src|..|g;s|$define|V4|g' > consumer/Consumer.csproj
cp ../Wide.cs consumer/
sed -i "/^CultureInfo.CurrentCulture/r ../Extra.txt" consumer/Release.cs
dotnet restore consumer ${NUGET_CONFIG:+--configfile "$NUGET_CONFIG"} -warnaserror
dotnet build consumer -c Release --no-restore -warnaserror
