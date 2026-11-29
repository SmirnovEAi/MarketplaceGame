import React, {useEffect,useRef,useState} from 'react';
import {createRoot} from 'react-dom/client';
import release from './release.json';
import './style.css';

const asset=(path)=>import.meta.env.BASE_URL+path;
const paths={
  download:'M12 3v11m-4-4 4 4 4-4M4 15v5h16v-5',
  box:'m3 7 9-4 9 4-9 5-9-5Zm0 0v10l9 5 9-5V7m-9 5v10M7 5l10 5',
  chart:'M3 20h18M5 16v-4m5 4V9m5 7V5m5 11V2',
  shop:'M3 10l2-6h14l2 6m-18 0c0 4 5 4 5 0 0 4 7 4 7 0 0 4 6 4 6 0M5 13v7h14v-7m-10 7v-5h4v5',
  monitor:'M3 4h18v13H3zM8 21h8m-4-4v4',
  keys:'M2 6h20v13H2zM5 10h1m3 0h1m3 0h1m3 0h1M7 15h10',
  close:'m6 6 12 12M18 6 6 18',
  pad:'M7 7h10c3 0 5 8 4 11-1 2-4 0-6-2H9c-2 2-5 4-6 2-1-3 1-11 4-11ZM6 11h5m-2.5-2.5v5m6.5-2.5h.1m2.5 2h.1'
};
function Icon({name,size=20}){return <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round"><path d={paths[name]}/></svg>}
function Brand(){return <a className="brand" href="#top"><img src={asset('art/logo.svg')} alt="" width="36" height="36"/>Marketplace<span>Game</span></a>}
const features=[['shop','Торговый зал','Подойдите к стеллажу или терминалу, чтобы открыть карточку товара. В каталоге 50 позиций в четырёх категориях.'],['box','Карточки товаров','Уточняйте материал, размер и назначение. Сразу видно, какие характеристики уже есть в описании и чего ещё не хватает.'],['chart','Аналитика спроса','Посмотрите прогноз перед сохранением. Завершите день и сравните новый рейтинг магазина с предыдущим.']];
function downloadHref(filename){return `https://raw.githubusercontent.com/SmirnovEAi/MarketplaceGame/refs/heads/main/public/downloads/${encodeURIComponent(filename)}`}
function detectedPlatform(){const platform=navigator.userAgentData?.platform||navigator.platform||navigator.userAgent;return /win/i.test(platform)?'windows':'macos'}
function DownloadDialog({dialog,suggested}){
 const choices=[['windows','Windows','x86_64 · ZIP'],['macos','macOS','Apple Silicon · ZIP']];
 return <dialog ref={dialog} aria-labelledby="dl-title" onClick={e=>{if(e.target===e.currentTarget)dialog.current.close()}}><div className="modalbody"><button aria-label="Закрыть" className="close" onClick={()=>dialog.current.close()}><Icon name="close"/></button><Icon name="download" size={30}/><h2 id="dl-title">Скачать игру</h2><p>Предложен вариант для этой операционной системы. Можно выбрать другой.</p><div className="download-options">{choices.map(([id,label,detail])=>{const item=release.platforms?.[id];return <a key={id} className={'download-option'+(id===suggested?' recommended':'')} href={downloadHref(item?.filename||'')}><span><b>{label}</b><small>{detail}{item?` · ${item.mb} МБ`:''}</small></span><Icon name="download" size={18}/></a>})}</div><hr/><p>В комплекте есть игра, единый Docker-образ PostgreSQL и сервера аналитики, а также инструкции. Для первого запуска требуется Docker Desktop; при загрузке архива это устройство определяется автоматически.</p></div></dialog>}
function InstallSection({suggested}){
 const choices=[['windows','Windows','x86_64','Распакуйте ZIP-архив и запустите start-game.bat. Скрипт поднимет PostgreSQL и сервер аналитики, затем откроет игру. Для запуска требуется Docker Desktop.'],['macos','macOS','Apple Silicon','Распакуйте ZIP-архив и запустите start-game.command. Скрипт поднимет PostgreSQL и сервер аналитики, затем откроет игру. Для запуска требуется Docker Desktop.']];
 return <section id="download" className="install"><div className="install-heading"><span className="rule"/><div><h2>Установка игры</h2><p>Выберите сборку для своей системы. Архив содержит игру, Compose-сервисы и инструкции.</p></div></div><div className="install-options">{choices.map(([id,label,architecture,instructions])=>{const item=release.platforms?.[id];return <article key={id} className={'install-card'+(id===suggested?' recommended':'')}><div className="install-title"><Icon name="monitor" size={21}/><div><h3>{label}</h3><small>{architecture}{item?` · ZIP · ${item.mb} МБ`:''}</small></div>{id===suggested&&<span className="platform-match">Подходит этому устройству</span>}</div><p>{instructions}</p><a className="btn primary" href={downloadHref(item?.filename||'')}><Icon name="download"/>Скачать для {label}</a></article>})}</div></section>
}
function App(){
 const dialog=useRef(null);
 const [spot,setSpot]=useState(null);
 const [suggested,setSuggested]=useState(detectedPlatform);
 const show=()=>{setSuggested(detectedPlatform());dialog.current.showModal()};
 useEffect(()=>{const handler=e=>{if(e.key==='Escape')setSpot(null)};window.addEventListener('keydown',handler);return()=>window.removeEventListener('keydown',handler)},[]);
 return <><header id="top"><div className="wrap nav"><Brand/><nav aria-label="Основная навигация"><a href="#about">Об игре</a><a href="#download">Установка</a><a href="#controls">Управление</a></nav><button className="navdl" onClick={show}><Icon name="download" size={16}/> Скачать</button></div></header>
 <main className="wrap">
 <section className="hero"><div className="intro"><p className="genre"><Icon name="pad" size={17}/> 2D-симулятор магазина</p><h1>Marketplace<br/><em>Game</em><span className="pixel" aria-hidden="true"/></h1><p className="lead">Откройте свой магазин, улучшайте карточки товаров и следите за тем, как решения продавца меняют рейтинг.</p><div className="actions"><button className="btn primary" onClick={show}><Icon name="download"/>Скачать игру</button><a className="btn secondary" href="#about">Об игре</a></div><p className="platform"><Icon name="monitor" size={15}/> Windows x86_64 <i/> macOS Apple Silicon</p></div>
 <figure className="showcase"><div className="windowbar"><span className="lights" aria-hidden="true"><b/><b/><b/></span><span>Торговый зал</span><Icon name="shop" size={17}/></div><div className="stage"><img className="shopart" alt="Пиксельная иллюстрация магазина со стеллажами и терминалом продавца" src={asset('art/shop.png')}/>{[['Терминал','Здесь открывается каталог магазина.'],['Стеллаж','Здесь выбирается товар для редактирования.']].map(([label,text],i)=><button key={label} className={'hot h'+i+(spot===i?' on':'')} onClick={()=>setSpot(spot===i?null:i)} aria-label={label} aria-expanded={spot===i}><span>+</span>{spot===i&&<strong>{label}<small>{text}</small></strong>}</button>)}</div><figcaption><span><i/> Иллюстрация игрового мира</span><span>2D / UNITY</span></figcaption></figure></section>
 <section id="about" className="about"><div className="sectionhead"><span className="rule"/> <h2>Внутри игры</h2></div><div className="cards">{features.map(([icon,title,copy],i)=><article key={title} className={'card card'+i}><div className="tile"><Icon name={icon} size={31}/></div><h3>{title}</h3><p>{copy}</p></article>)}</div></section><InstallSection suggested={suggested}/>
 <section id="controls" className="controls"><div><Icon name="keys" size={25}/><h2>Управление</h2></div><dl><div><dt><kbd>W</kbd><kbd>A</kbd><kbd>S</kbd><kbd>D</kbd></dt><dd>Движение по залу</dd></div><div><dt><kbd>E</kbd></dt><dd>Открыть карточку</dd></div><div><dt><kbd>Esc</kbd></dt><dd>Вернуться назад</dd></div></dl></section>
 </main><footer className="wrap"><Brand/><button className="textlink" onClick={show}>Скачать игру</button></footer><DownloadDialog dialog={dialog} suggested={suggested}/></>
}
createRoot(document.getElementById('root')).render(<App/>);
