#!/bin/bash
set -e

cd ..

echo "Building and pushing all images..."

docker build -t konstantmk/wagon-service:latest -f Services/WagonService/Dockerfile .
docker push konstantmk/wagon-service:latest

docker build -t konstantmk/train-service:latest -f Services/TrainService/Dockerfile .
docker push konstantmk/train-service:latest

docker build -t konstantmk/station-service:latest -f Services/StationService/Dockerfile .
docker push konstantmk/station-service:latest

docker build -t konstantmk/auth-service:latest -f Services/AuthService/Dockerfile .
docker push konstantmk/auth-service:latest

docker build -t konstantmk/api:latest -f Api/Dockerfile .
docker push konstantmk/api:latest

docker build -t konstantmk/web:latest -f Web/Dockerfile .
docker push konstantmk/web:latest

echo "Done! All images pushed to Docker Hub."
